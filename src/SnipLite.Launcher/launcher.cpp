// Keep this program CET-compatible: check the same process state as CoreCLR
// before loading any managed code. See runtime v10.0.16 vm/threads.cpp,
// Thread::StaticInitialize and InitializeSpecialUserModeApc.
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <VersionHelpers.h>
#include <immintrin.h>
#include <string>
#include <cwchar>
#include <cstring>

enum class Route { Standard, Compatibility };
constexpr Route choose(bool shadowStack, bool contextApc) {
    return shadowStack && !contextApc ? Route::Compatibility : Route::Standard;
}
static_assert(choose(false,false) == Route::Standard);
static_assert(choose(false,true) == Route::Standard);
static_assert(choose(true,true) == Route::Standard);
static_assert(choose(true,false) == Route::Compatibility);

// Only probe the launcher's calling thread. No other process or thread is involved.
static void CALLBACK noop(ULONG_PTR) {}
static bool hasContextApc() {
    USHORT machine = 0, native = 0;
    if (IsWow64Process2(GetCurrentProcess(), &machine, &native) &&
        native == IMAGE_FILE_MACHINE_ARM64 && !IsWindowsVersionOrGreater(10,0,26100)) {
        return false;
    }
    const auto address = GetProcAddress(GetModuleHandleW(L"kernel32.dll"), "QueueUserAPC2");
    if (!address) return false;
    decltype(&QueueUserAPC2) probe = nullptr;
    static_assert(sizeof(probe) == sizeof(address));
    std::memcpy(&probe, &address, sizeof(probe));
    constexpr auto flags = static_cast<QUEUE_USER_APC_FLAGS>(
        QUEUE_USER_APC_FLAGS_SPECIAL_USER_APC | QUEUE_USER_APC_CALLBACK_DATA_CONTEXT);
    return probe(noop, GetCurrentThread(), 0, flags) != FALSE;
}

static int error(DWORD code) {
    wchar_t* message = nullptr;
    if (FormatMessageW(FORMAT_MESSAGE_ALLOCATE_BUFFER | FORMAT_MESSAGE_FROM_SYSTEM |
                       FORMAT_MESSAGE_IGNORE_INSERTS, nullptr, code, 0,
                       reinterpret_cast<LPWSTR>(&message), 0, nullptr)) {
        MessageBoxW(nullptr, message, L"SnipLite", MB_OK | MB_ICONERROR);
        LocalFree(message);
    }
    return 1;
}

int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR args, int) {
    wchar_t file[32768];
    const DWORD length = GetModuleFileNameW(nullptr, file, _countof(file));
    if (!length || length >= _countof(file)) return error(ERROR_FILENAME_EXCED_RANGE);
    const auto slash = wcsrchr(file, L'\\');
    if (!slash) return error(ERROR_BAD_PATHNAME);
    const std::wstring root(file, static_cast<size_t>(slash - file + 1));
    const bool shadow = _rdsspq() != 0;
    const bool compat = choose(shadow, shadow && hasContextApc()) == Route::Compatibility;
    const auto host = root + (compat ? L"app\\SnipLite.Compat.exe" : L"app\\SnipLite.exe");
    // Preserve the original quoted argument tail and working directory. Never invoke a shell.
    std::wstring command = L"\"" + host + L"\"";
    if (*args) { command += L' '; command += args; }
    if (command.size() >= 32767) return error(ERROR_FILENAME_EXCED_RANGE);
    STARTUPINFOW si{};
    si.cb = sizeof(si);
    PROCESS_INFORMATION child{};
    if (!CreateProcessW(host.c_str(), command.data(), nullptr, nullptr, FALSE, 0,
                        nullptr, nullptr, &si, &child)) return error(GetLastError());
    CloseHandle(child.hThread);

    // The elevated settings helper's caller needs the real exit status. Never
    // keep the native launcher resident for the normal tray session.
    DWORD code = 0;
    if (wcsstr(args, L"--startup-admin:") == args ||
        wcsstr(args, L"--restart-as-administrator ") == args) {
        if (WaitForSingleObject(child.hProcess, INFINITE) != WAIT_OBJECT_0 ||
            !GetExitCodeProcess(child.hProcess, &code)) code = 1;
    }
    CloseHandle(child.hProcess);
    return static_cast<int>(code);
}
