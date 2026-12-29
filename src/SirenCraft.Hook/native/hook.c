// 由 Windows 消息钩子加载进游戏的小模块。只做一件事：收到本程序发来的消息时，在游戏自己的线程上问一次或用一次技能。
// 不改写游戏的代码和数据，不看键盘鼠标，不联网，不读写文件。
#include <windows.h>
#include <stdint.h>

enum { Idle, Waiting, Running, Done };
enum { Used = 1, NotUsable, Refused, BadAddress };

typedef struct
{
    volatile LONG state;
    LONG number;                    // 第几条命令，和消息里带的一致才执行
    DWORD process;                  // 只在这个进程里执行
    DWORD type, id;                 // 技能
    DWORD press;                    // 0 只问能不能用，1 真的用
    DWORD manager, use, status;     // 相对游戏主模块的地址
    DWORD result, reason;           // 结果；游戏说不能用时的原因编号
} Order;

// 本程序和游戏加载的是同一个文件，这一段内存两边共用
#pragma section("shared", read, write, shared)
__declspec(allocate("shared")) Order order = { 0 };

typedef uint8_t (*UseAction)(void* manager, uint32_t type, uint32_t id, uint64_t target, uint32_t extra, uint32_t mode, uint32_t route, uint8_t* area);
typedef uint32_t (*GetActionStatus)(void* manager, uint32_t type, uint32_t id, uint64_t target, uint8_t recast, uint8_t casting, uint32_t* extra);

static UINT message;

__declspec(dllexport) Order* SirenOrder(void) { return &order; }
__declspec(dllexport) UINT SirenMessage(void) { return message; }

// 地址必须落在游戏主模块里，函数还必须在可执行的部分
static void* Inside(DWORD at, BOOL code)
{
    BYTE* base = (BYTE*)GetModuleHandleW(NULL);
    MEMORY_BASIC_INFORMATION m;
    if (!at || !VirtualQuery(base + at, &m, sizeof m) || m.State != MEM_COMMIT || m.AllocationBase != base) return NULL;
    BOOL runs = (m.Protect & (PAGE_EXECUTE | PAGE_EXECUTE_READ | PAGE_EXECUTE_READWRITE | PAGE_EXECUTE_WRITECOPY)) != 0;
    return runs == code ? base + at : NULL;
}

static void Carry(void)
{
    const uint64_t nobody = 0xE0000000;
    void* manager = Inside(order.manager, FALSE);
    UseAction use = (UseAction)Inside(order.use, TRUE);
    GetActionStatus status = (GetActionStatus)Inside(order.status, TRUE);
    if (!manager || !use || !status) { order.result = BadAddress; return; }
    order.reason = status(manager, order.type, order.id, nobody, TRUE, TRUE, NULL);
    if (order.reason) { order.result = NotUsable; return; }
    order.result = !order.press || use(manager, order.type, order.id, nobody, 0, 0, 0, NULL) ? Used : Refused;
}

__declspec(dllexport) LRESULT CALLBACK SirenHook(int code, WPARAM w, LPARAM l)
{
    MSG* m = (MSG*)l;
    if (code == HC_ACTION && w == PM_REMOVE && message && m->message == message)
    {
        if (order.process == GetCurrentProcessId() && order.number == (LONG)m->wParam && InterlockedCompareExchange(&order.state, Running, Waiting) == Waiting)
        {
            Carry();
            InterlockedExchange(&order.state, Done);
        }
        m->message = WM_NULL; // 游戏不认识这条消息，别让它看见
    }
    return CallNextHookEx(NULL, code, w, l);
}

BOOL WINAPI DllMain(HINSTANCE self, DWORD why, LPVOID reserved)
{
    (void)reserved;
    if (why == DLL_PROCESS_ATTACH) { DisableThreadLibraryCalls(self); message = RegisterWindowMessageW(L"SirenCraft.Hook"); }
    return TRUE;
}
