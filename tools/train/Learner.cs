using SirenCraft.Core;
using SirenCraft.Solver;

namespace SirenCraft.Training;

public struct Sample
{
    public CraftState State;
    public CraftSpec Spec;
    public float Target;
    /// <summary>剩余用时，以 <see cref="ValueNet.TimeUnit"/> 为单位</summary>
    public float Seconds;
}

/// <summary>用交叉熵和 Adam 训练 <see cref="ValueNet"/>。梯度按线程分开累计再相加，线程数固定时结果可复现。</summary>
public sealed class Learner(ValueNet net, int threads)
{
    /// <summary>用时误差相对成功率误差的分量：要小，别让它挤占成功率的精度</summary>
    private const float TimeWeight = 0.05f;
    private readonly float[][] _gradients = [.. Enumerable.Range(0, threads).Select(_ => new float[ValueNet.Count])];
    private readonly float[] _m = new float[ValueNet.Count], _v = new float[ValueNet.Count];
    private long _steps;

    /// <summary>返回平均损失（已减去目标自身的熵，0 为完美）。</summary>
    public double Step(Sample[] data, int from, int count, float rate)
    {
        var loss = new double[threads];
        Parallel.For(0, threads, new ParallelOptions { MaxDegreeOfParallelism = threads }, t =>
        {
            var g = _gradients[t];
            Array.Clear(g);
            int a = from + (int)((long)count * t / threads), b = from + (int)((long)count * (t + 1) / threads);
            for (var i = a; i < b; i++) loss[t] += Backward(data[i], g);
        });

        _steps++;
        const float b1 = 0.9f, b2 = 0.999f;
        float c1 = 1 / (1 - MathF.Pow(b1, _steps)), c2 = 1 / (1 - MathF.Pow(b2, _steps));
        const int chunk = 4096;
        Parallel.For(0, (ValueNet.Count + chunk - 1) / chunk, new ParallelOptions { MaxDegreeOfParallelism = threads }, c =>
        {
            for (int i = c * chunk, end = Math.Min(ValueNet.Count, i + chunk); i < end; i++)
            {
                var g = 0f;
                foreach (var part in _gradients) g += part[i];
                g /= count;
                _m[i] = b1 * _m[i] + (1 - b1) * g;
                _v[i] = b2 * _v[i] + (1 - b2) * g * g;
                net.P[i] -= rate * _m[i] * c1 / (MathF.Sqrt(_v[i] * c2) + 1e-8f);
            }
        });
        return loss.Sum() / count;
    }

    /// <summary>核对用：这批样本的梯度之和、损失之和。</summary>
    public float[] GradientOf(Sample[] data) { var g = new float[ValueNet.Count]; foreach (var x in data) Backward(x, g); return g; }
    public double LossOf(Sample[] data) { var g = _gradients[0]; return data.Sum(x => Backward(x, g)); }

    private double Backward(in Sample x, float[] g)
    {
        const int W = ValueNet.Wide, N = ValueNet.Narrow;
        Span<int> index = stackalloc int[Encoder.MaxActive];
        Span<float> weight = stackalloc float[Encoder.MaxActive];
        Span<float> h1 = stackalloc float[W], h2 = stackalloc float[N], h3 = stackalloc float[N], d1 = stackalloc float[W], d2 = stackalloc float[N];
        var n = Encoder.EncodeCraft(x.Spec, index, weight);
        n += Encoder.Encode(x.Spec, x.State, index[n..], weight[n..]);
        var z = net.Logit(net.P.AsSpan(ValueNet.Bias1, W), index[..n], weight[..n], h1, h2, h3);
        var y = ValueNet.Sigmoid(z);
        var error = y - x.Target;

        var timeMiss = net.SecondsOf(h3) - x.Seconds;
        var timeError = TimeWeight * timeMiss;

        d1.Clear(); d2.Clear();
        g[ValueNet.Bias5] += timeError;
        ValueNet.AddScaled(g.AsSpan(ValueNet.Weight5, N), h3, timeError);
        g[ValueNet.Bias4] += error;
        ValueNet.AddScaled(g.AsSpan(ValueNet.Weight4, N), h3, error);
        for (var j = 0; j < N; j++)
        {
            if (h3[j] <= 0) continue;
            var e = error * net.P[ValueNet.Weight4 + j] + timeError * net.P[ValueNet.Weight5 + j];
            g[ValueNet.Bias3 + j] += e;
            ValueNet.AddScaled(g.AsSpan(ValueNet.Weight3 + j * N, N), h2, e);
            ValueNet.AddScaled(d2, net.P.AsSpan(ValueNet.Weight3 + j * N, N), e);
        }
        for (var j = 0; j < N; j++)
        {
            if (h2[j] <= 0) continue;
            g[ValueNet.Bias2 + j] += d2[j];
            ValueNet.AddScaled(g.AsSpan(ValueNet.Weight2 + j * W, W), h1, d2[j]);
            ValueNet.AddScaled(d1, net.P.AsSpan(ValueNet.Weight2 + j * W, W), d2[j]);
        }
        for (var i = 0; i < W; i++) if (h1[i] <= 0) d1[i] = 0;
        ValueNet.AddScaled(g.AsSpan(ValueNet.Bias1, W), d1, 1);
        for (var k = 0; k < n; k++)
            ValueNet.AddScaled(g.AsSpan(index[k] * W, W), d1, weight[k]);

        static double H(double t, double p) => (t > 0 ? -t * Math.Log(Math.Max(p, 1e-12)) : 0) + (t < 1 ? -(1 - t) * Math.Log(Math.Max(1 - p, 1e-12)) : 0);
        return H(x.Target, y) - H(x.Target, x.Target) + 0.5 * TimeWeight * timeMiss * timeMiss;
    }
}
