#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using Artisan;
using Artisan.CraftingLogic;
using Artisan.CraftingLogic.CraftData;
using Artisan.CraftingLogic.Solvers;
using SirenCraft.Arena;
using SirenCraft.Core;
using ACraft = Artisan.CraftingLogic.CraftState;
using AStep = Artisan.CraftingLogic.StepState;
using ASim = Artisan.CraftingLogic.Simulator;
using ASolver = Artisan.CraftingLogic.Solver;
using Skills = Artisan.GameData.Character.Skills;
using State = SirenCraft.Core.CraftState;

namespace SirenCraft.ArenaTool;

/// <summary>
/// 让 Artisan 的求解器来做。仿照插件的实际流程（Crafting.cs 与 CraftingProcessor.cs）：
/// 配方只在开工时翻译一次；每步的进展、品质、耐久、buff 以"游戏"（我们的模拟器）为准，
/// 游戏里看不到的簿记（上一个技能、已用次数、求解器自己写入的标记）沿用 Artisan 的预测。
/// </summary>
public sealed class ArtisanPolicy : IPolicy
{
    public enum Mode { Default, RulesOnly, MissionSkills }

    private static readonly ISolverDefinition[] Definitions = [new StandardSolverDefinition(), new ProgressOnlySolverDefinition(), new ExpertSolverDefinition()];
    private static readonly Dictionary<uint, CraftAction> FromGame = ActionInfo.All.ToArray().Where(a => a.Action != CraftAction.None).ToDictionary(a => a.GameId, a => a.Action);

    private readonly ACraft _craft;
    private readonly ASolver _solver;
    private readonly Configuration _config = new();
    private AStep _step, _predicted;

    public string SolverName => _solver.GetType().Name;
    public ACraft Craft => _craft;
    /// <summary>给出后，每一步都把 Artisan 自己的预测和我们的状态逐项比较，不同的字段名交给它。</summary>
    public Action<string, AStep, AStep> OnDifference { get; init; }
    /// <summary>给出后，动作由它来选，Artisan 只负责逐步复算，用来核对别的打法有没有钻模拟器的空子。</summary>
    public IPolicy Driver { get; init; }

    public ArtisanPolicy(Match m, Mode mode = Mode.Default)
    {
        _craft = Translate(m);
        var charges = Math.Max(m.Spec.MaterialMiracleCharges, m.Spec.SteadyHandCharges);
        if (mode == Mode.MissionSkills)
            _config.MaxMaterialMiracles = charges;
        if (mode == Mode.RulesOnly)
            _config.ExpertSolverLookahead = _config.StandardSolverLookahead = false;

        P.Config = _config;
        _solver = Definitions.SelectMany(d => d.Flavours(_craft)).Where(f => f.UnsupportedReason == "").MinBy(f => f.Priority).CreateSolver(_craft);
        if (_solver is ExpertSolver expert)
        {
            var profile = _config.ExpertSolverProfiles.GetDefaultProfile();
            profile.SetPerRecipeSettings(new());
            if (mode == Mode.MissionSkills)
            {
                profile.Settings.OverrideCosmicRecipeSettings = true;
                profile.Settings.MaxMaterialMiracleUses = profile.Settings.MaxSteadyUses = charges;
            }
            expert.SetActiveProfile(profile);
        }
    }

    public CraftAction Decide(in State state)
    {
        P.Config = _config;
        _step = Read(state, _predicted);
        if (_predicted != null && OnDifference != null)
            Audit(_predicted, _step);
        if (Driver != null) return Driver.Decide(state);
        var action = _solver.Solve(_craft, _step).Action;
        return action == Skills.None ? CraftAction.None
            : FromGame.TryGetValue((uint)action, out var a) ? a : throw new InvalidOperationException($"Artisan 给出了未知技能 {action}");
    }

    public void Observe(CraftAction action, bool success, in State next)
    {
        // 与插件收到服务器回包时的处理相同：成败已知，球色随后以游戏为准
        var (result, p) = ASim.Execute(_craft, _step, (Skills)ActionInfo.Of(action).GameId, success ? 0 : 1, 1);
        if (result == ASim.ExecuteResult.CantUse)
            OnDifference?.Invoke($"Artisan 认为不能用{ActionInfo.Of(action).Name}", _step, _step);
        p.Condition = (Artisan.CraftingLogic.CraftData.Condition)next.Condition;
        _predicted = p;
    }

    private static ACraft Translate(Match m)
    {
        var (r, s, c) = (m.Recipe, m.Spec, m.Crafter);
        var row = m.Data.LevelRow(r, c.Level);
        var stats = c.Total;
        var craft = new ACraft
        {
            ItemId = (uint)r.Item, RecipeId = (uint)r.Id,
            StatCraftsmanship = stats.Craftsmanship, StatControl = stats.Control, StatCP = stats.CP, StatLevel = c.Level,
            UnlockedManipulation = c.ManipulationUnlocked, Specialist = c.Specialist, SplendorCosmic = c.EnhancedGood,
            CraftHQ = r.CanHq, CraftCollectible = r.Collectable, CraftExpert = s.Expert, CraftLevel = row.Level,
            CraftDurability = s.MaxDurability, CraftProgress = s.MaxProgress, CraftQualityMax = s.MaxQuality,
            CraftProgressDivider = row.ProgressDiv, CraftProgressModifier = row.ProgressMod, CraftQualityDivider = row.QualityDiv, CraftQualityModifier = row.QualityMod,
            CraftRequiredQuality = r.RequiredQuality, IsCosmic = r.Mission != 0, InitialQuality = s.InitialQuality,
            // 重建用的收藏品；默认设置下不影响求解
            IshgardExpert = s.Expert && r.Collectable && r.Name.Contains("重建用"),
            ConditionFlags = (ConditionFlags)row.Conditions,
            MissionHasMaterialMiracle = s.MaterialMiracleCharges > 0, MissionHasSteadyHand = s.SteadyHandCharges > 0,
            CurrentSteadyHandCharges = s.SteadyHandCharges > 0 ? 2 : 0, // 插件里写死为 2
        };
        if (r.Collectable)
        {
            (craft.CraftQualityMin1, craft.CraftQualityMin2, craft.CraftQualityMin3) = s.Tiers;
            if (craft.CraftQualityMin3 == 0)
                (craft.CraftQualityMin2, craft.CraftQualityMin3) = (craft.CraftQualityMin1, craft.CraftQualityMin2);
        }
        else if (r.RequiredQuality > 0)
            craft.CraftQualityMin1 = craft.CraftQualityMin2 = craft.CraftQualityMin3 = craft.CraftQualityMax = r.RequiredQuality;
        else if (r.CanHq)
            craft.CraftQualityMin3 = craft.CraftQualityMax;

        if (ASim.BaseProgress(craft) != s.BaseProgress || ASim.BaseQuality(craft) != s.BaseQuality)
            throw new InvalidOperationException($"{r.Name}: 两边算出的基础进展或品质不同");
        return craft;
    }

    private static AStep Read(in State st, AStep p) => new()
    {
        Index = st.Step, Progress = st.Progress, Quality = st.Quality, Durability = st.Durability, RemainingCP = st.CP,
        Condition = (Artisan.CraftingLogic.CraftData.Condition)st.Condition,
        IQStacks = st.InnerQuiet, WasteNotLeft = st.WasteNot, ManipulationLeft = st.Manipulation, GreatStridesLeft = st.GreatStrides,
        InnovationLeft = st.Innovation, VenerationLeft = st.Veneration, MuscleMemoryLeft = st.MuscleMemory, FinalAppraisalLeft = st.FinalAppraisal,
        CarefulObservationLeft = st.CarefulObservationLeft, HeartAndSoulActive = st.HeartAndSoulActive, HeartAndSoulAvailable = st.HeartAndSoulReady,
        TrainedPerfectionActive = st.TrainedPerfectionActive, TrainedPerfectionAvailable = st.TrainedPerfectionReady,
        QuickInnoLeft = st.QuickInnovationLeft, QuickInnoAvailable = st.QuickInnovationLeft > 0 && st.Innovation == 0, ExpedienceLeft = st.Expedience,
        MaterialMiracleCharges = st.MaterialMiracleLeft, MaterialMiracleActive = st.MaterialMiracleMs > 0, MaterialMiracleSecondsLeft = st.MaterialMiracleMs / 1000f,
        SteadyHandCharges = st.SteadyHandLeft, SteadyHandLeft = st.SteadyHand,

        PrevCondition = p?.PrevCondition ?? default, PrevActionFailed = p?.PrevActionFailed ?? false, PrevComboAction = p?.PrevComboAction ?? Skills.None,
        MaterialMiraclesUsed = p?.MaterialMiraclesUsed ?? 0, PrevMaterialMiracleActive = p?.PrevMaterialMiracleActive ?? false, SteadyHandsUsed = p?.SteadyHandsUsed ?? 0,
        ObserveCounter = p?.ObserveCounter ?? 0, ExpertEmergency = p?.ExpertEmergency ?? false, ExpertMiracleTrigger = p?.ExpertMiracleTrigger ?? false,
    };

    private static readonly System.Reflection.FieldInfo[] Fields = typeof(AStep).GetFields();

    private void Audit(AStep predicted, AStep actual)
    {
        predicted.Quality = Math.Min(predicted.Quality, _craft.CraftQualityMax);
        var seen = actual with { Quality = Math.Min(actual.Quality, _craft.CraftQualityMax) };
        foreach (var f in Fields)
            if (!Equals(f.GetValue(predicted), f.GetValue(seen)))
                OnDifference(f.Name, predicted, seen);
    }
}
