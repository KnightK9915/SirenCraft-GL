// 测试用的假游戏：一个有窗口、每 16 毫秒处理一次消息的进程，里面放着参数和真游戏一样的函数，把每次调用记下来。
#include <windows.h>
#include <stdint.h>
#include <stdio.h>

__declspec(dllexport) struct { int uses, asks, strange, wrongThread; uint32_t type, id, blocked, sleep; DWORD thread; int bad; } manager = { 0 };

__declspec(dllexport) __declspec(noinline) uint8_t UseAction(void* self, uint32_t type, uint32_t id, uint64_t target, uint32_t extra, uint32_t mode, uint32_t route, uint8_t* area)
{
    if (self != &manager || target != 0xE0000000 || extra || mode || route || area) manager.bad++;
    if (GetCurrentThreadId() != manager.thread) manager.wrongThread++;
    manager.type = type; manager.id = id;
    return ++manager.uses, id != 7;     // 7 号技能游戏总是拒绝
}

__declspec(dllexport) __declspec(noinline) uint32_t GetActionStatus(void* self, uint32_t type, uint32_t id, uint64_t target, uint8_t recast, uint8_t casting, uint32_t* extra)
{
    (void)type;
    if (self != &manager || target != 0xE0000000 || recast != 1 || casting != 1 || extra) manager.bad++;
    manager.asks++;
    return id == 9 ? 579 : 0;           // 9 号技能现在用不了
}

static LRESULT CALLBACK Proc(HWND w, UINT m, WPARAM a, LPARAM b)
{
    if (m >= 0xC000) manager.strange++; // 没被钩子拿掉的消息
    if (m == WM_APP) { Sleep((DWORD)a); return 0; }
    if (m == WM_APP + 1) { printf("%d %d %d %d %u %u %d\n", manager.uses, manager.asks, manager.bad, manager.wrongThread, manager.type, manager.id, manager.strange); fflush(stdout); return 0; }
    if (m == WM_DESTROY) PostQuitMessage(0);
    return DefWindowProcW(w, m, a, b);
}

int main(void)
{
    WNDCLASSW c = { 0 };
    c.lpfnWndProc = Proc; c.lpszClassName = L"SirenFakeGame"; c.hInstance = GetModuleHandleW(NULL);
    RegisterClassW(&c);
    HWND w = CreateWindowW(c.lpszClassName, L"SirenCraft 测试窗口", WS_OVERLAPPEDWINDOW, 0, 0, 200, 100, NULL, NULL, c.hInstance, NULL);
    manager.thread = GetCurrentThreadId();
    BYTE* b = (BYTE*)c.hInstance;
    printf("%llu %x %x %x\n", (unsigned long long)(uintptr_t)w, (unsigned)((BYTE*)&manager - b), (unsigned)((BYTE*)&UseAction - b), (unsigned)((BYTE*)&GetActionStatus - b)); fflush(stdout);
    for (ULONGLONG end = GetTickCount64() + 90000; GetTickCount64() < end; Sleep(16))
        for (MSG m; PeekMessageW(&m, NULL, 0, 0, PM_REMOVE); DispatchMessageW(&m)) if (m.message == WM_QUIT) return 0;
    return 0;
}
