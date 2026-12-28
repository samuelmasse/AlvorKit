#define WIN32_LEAN_AND_MEAN
#include <windows.h>

#define PATH_CAP 32768

#ifdef ALVOR_TRAMPOLINE_WINDOWS
const char AlvorTrampolineSignature[] = "ALVOR_TRAMPOLINE_V1_WINDOWS";
#else
const char AlvorTrampolineSignature[] = "ALVOR_TRAMPOLINE_V1_CONSOLE";
#endif

#pragma comment(linker, "/INCLUDE:AlvorTrampolineSignature")

#pragma function(memcpy)
void *memcpy(void *dst, const void *src, size_t n) {
    volatile unsigned char *d = (volatile unsigned char *)dst;
    const volatile unsigned char *s = (const volatile unsigned char *)src;
    for (size_t i = 0; i < n; i++) d[i] = s[i];
    return dst;
}

static wchar_t gSelfPath[PATH_CAP];
static wchar_t gLaunchDir[PATH_CAP];
static wchar_t gParentDir[PATH_CAP];
static wchar_t gSnapDir[PATH_CAP];
static wchar_t gTargetExe[PATH_CAP];
static wchar_t gChildCmd[PATH_CAP];
static wchar_t gCurrentPath[PATH_CAP];
static wchar_t gExeName[512];
static wchar_t gSnapName[512];
static wchar_t gAfterSnap[512];

static size_t WLen(const wchar_t *s) {
    size_t n = 0;
    while (s[n] != L'\0') n++;
    return n;
}

static BOOL WCopy(wchar_t *dst, size_t cap, const wchar_t *src) {
    size_t n = WLen(src);
    if (n + 1 > cap) return FALSE;
    for (size_t i = 0; i <= n; i++) dst[i] = src[i];
    return TRUE;
}

static BOOL WAppend(wchar_t *dst, size_t cap, const wchar_t *src) {
    size_t d = WLen(dst);
    size_t s = WLen(src);
    if (d + s + 1 > cap) return FALSE;
    for (size_t i = 0; i <= s; i++) dst[d + i] = src[i];
    return TRUE;
}

static BOOL WEqual(const wchar_t *a, const wchar_t *b) {
    while (*a != L'\0' && *b != L'\0') {
        if (*a++ != *b++) return FALSE;
    }
    return *a == *b;
}

static const wchar_t *FindLastSlash(const wchar_t *s) {
    const wchar_t *last = NULL;
    for (const wchar_t *p = s; *p != L'\0'; p++) {
        if (*p == L'\\' || *p == L'/') last = p;
    }
    return last;
}

static const wchar_t *SkipExeToken(const wchar_t *p) {
    while (*p == L' ' || *p == L'\t') p++;
    if (*p == L'"') {
        p++;
        while (*p != L'\0' && *p != L'"') p++;
        if (*p == L'"') p++;
    } else {
        while (*p != L'\0' && *p != L' ' && *p != L'\t') p++;
    }
    return p;
}

static BOOL IsValidSnapshotName(const wchar_t *name) {
    if (name[0] == L'\0') return FALSE;
    for (const wchar_t *p = name; *p != L'\0'; p++) {
        wchar_t c = *p;
        if (c == L'\\' || c == L'/' || c == L':' || c < 32) return FALSE;
        if (c == L'.' && p[1] == L'.') return FALSE;
    }
    return TRUE;
}

static BOOL ReadCurrentSnapshot(const wchar_t *dir, wchar_t *outName, size_t outCap) {
    if (!WCopy(gCurrentPath, PATH_CAP, dir) || !WAppend(gCurrentPath, PATH_CAP, L"\\.current")) return FALSE;

    HANDLE file = CreateFileW(
        gCurrentPath, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE,
        NULL, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, NULL);
    if (file == INVALID_HANDLE_VALUE) return FALSE;

    char buf[512];
    DWORD read = 0;
    BOOL ok = ReadFile(file, buf, sizeof(buf) - 1, &read, NULL);
    CloseHandle(file);
    if (!ok || read == 0) return FALSE;

    DWORD start = (read >= 3 && (unsigned char)buf[0] == 0xEF &&
        (unsigned char)buf[1] == 0xBB && (unsigned char)buf[2] == 0xBF) ? 3 : 0;
    while (read > start && (buf[read - 1] == '\r' || buf[read - 1] == '\n' ||
        buf[read - 1] == ' ' || buf[read - 1] == '\t')) {
        read--;
    }
    if (read <= start) return FALSE;

    int written = MultiByteToWideChar(CP_UTF8, 0, buf + start, (int)(read - start), outName, (int)(outCap - 1));
    if (written <= 0) return FALSE;
    outName[written] = L'\0';
    return IsValidSnapshotName(outName);
}

static void DeleteTreeBestEffort(const wchar_t *dirPath, int depth) {
    size_t len = WLen(dirPath);
    if (depth > 32 || len + 4 >= PATH_CAP) return;

    wchar_t *pattern = (wchar_t *)HeapAlloc(GetProcessHeap(), 0, (len + 4) * sizeof(wchar_t));
    if (pattern == NULL) return;
    WCopy(pattern, len + 4, dirPath);
    WAppend(pattern, len + 4, L"\\*");

    WIN32_FIND_DATAW fd;
    HANDLE find = FindFirstFileW(pattern, &fd);
    HeapFree(GetProcessHeap(), 0, pattern);

    if (find != INVALID_HANDLE_VALUE) {
        do {
            if (WEqual(fd.cFileName, L".") || WEqual(fd.cFileName, L"..")) continue;
            size_t childCap = len + WLen(fd.cFileName) + 3;
            wchar_t *child = (wchar_t *)HeapAlloc(GetProcessHeap(), 0, childCap * sizeof(wchar_t));
            if (child == NULL) continue;
            WCopy(child, childCap, dirPath);
            WAppend(child, childCap, L"\\");
            WAppend(child, childCap, fd.cFileName);

            if ((fd.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) != 0) {
                if ((fd.dwFileAttributes & FILE_ATTRIBUTE_REPARSE_POINT) != 0) RemoveDirectoryW(child);
                else DeleteTreeBestEffort(child, depth + 1);
            } else {
                SetFileAttributesW(child, FILE_ATTRIBUTE_NORMAL);
                DeleteFileW(child);
            }
            HeapFree(GetProcessHeap(), 0, child);
        } while (FindNextFileW(find, &fd));
        FindClose(find);
    }

    SetFileAttributesW(dirPath, FILE_ATTRIBUTE_NORMAL);
    RemoveDirectoryW(dirPath);
}

#ifndef ALVOR_TRAMPOLINE_WINDOWS
static BOOL WINAPI ConsoleCtrlIgnore(DWORD ctrlType) {
    return ctrlType == CTRL_C_EVENT || ctrlType == CTRL_BREAK_EVENT;
}
#endif

static void WriteStderr(const char *msg) {
    HANDLE err = GetStdHandle(STD_ERROR_HANDLE);
    if (err == INVALID_HANDLE_VALUE || err == NULL) return;
    DWORD n = 0;
    while (msg[n] != '\0') n++;
    DWORD written = 0;
    WriteFile(err, msg, n, &written, NULL);
}

static void ZeroBytes(void *ptr, size_t size) {
    volatile unsigned char *p = (volatile unsigned char *)ptr;
    for (size_t i = 0; i < size; i++) p[i] = 0;
}

static UINT RunTrampoline(void) {
    DWORD selfLen = GetModuleFileNameW(NULL, gSelfPath, PATH_CAP);
    const wchar_t *slash1 = (selfLen > 0 && selfLen < PATH_CAP) ? FindLastSlash(gSelfPath) : NULL;
    if (slash1 == NULL || !WCopy(gExeName, 512, slash1 + 1)) {
        WriteStderr("alvor-trampoline: failed to resolve executable path.\r\n");
        return 126;
    }

    size_t dirLen = (size_t)(slash1 - gSelfPath);
    for (size_t i = 0; i < dirLen; i++) gLaunchDir[i] = gSelfPath[i];
    gLaunchDir[dirLen] = L'\0';

    const wchar_t *slash2 = FindLastSlash(gLaunchDir);
    if (slash2 == NULL) {
        WriteStderr("alvor-trampoline: unexpected launch directory.\r\n");
        return 126;
    }

    size_t parentLen = (size_t)(slash2 - gLaunchDir);
    for (size_t i = 0; i < parentLen; i++) gParentDir[i] = gLaunchDir[i];
    gParentDir[parentLen] = L'\0';

    if (!ReadCurrentSnapshot(gLaunchDir, gSnapName, 512)) {
        WriteStderr("alvor-trampoline: missing or invalid .current snapshot pointer. Rebuild the project.\r\n");
        return 126;
    }

    if (!WCopy(gSnapDir, PATH_CAP, gParentDir) || !WAppend(gSnapDir, PATH_CAP, L"\\") ||
        !WAppend(gSnapDir, PATH_CAP, gSnapName) || !WCopy(gTargetExe, PATH_CAP, gSnapDir) ||
        !WAppend(gTargetExe, PATH_CAP, L"\\") || !WAppend(gTargetExe, PATH_CAP, gExeName)) {
        return 126;
    }

    SetEnvironmentVariableW(L"ALVOR_LAUNCH_DIR", gLaunchDir);

    const wchar_t *tail = SkipExeToken(GetCommandLineW());
    if (!WCopy(gChildCmd, PATH_CAP, L"\"") || !WAppend(gChildCmd, PATH_CAP, gTargetExe) ||
        !WAppend(gChildCmd, PATH_CAP, L"\"") || !WAppend(gChildCmd, PATH_CAP, tail)) {
        WriteStderr("alvor-trampoline: command line too long.\r\n");
        return 126;
    }

#ifndef ALVOR_TRAMPOLINE_WINDOWS
    SetConsoleCtrlHandler(ConsoleCtrlIgnore, TRUE);
#endif

    STARTUPINFOW si;
    PROCESS_INFORMATION pi;
    ZeroBytes(&si, sizeof(si));
    ZeroBytes(&pi, sizeof(pi));
    si.cb = sizeof(si);

    if (!CreateProcessW(gTargetExe, gChildCmd, NULL, NULL, TRUE, 0, NULL, NULL, &si, &pi)) {
        WriteStderr("alvor-trampoline: failed to launch snapshot executable.\r\n");
        return 126;
    }

    WaitForSingleObject(pi.hProcess, INFINITE);

    DWORD exitCode = 0;
    GetExitCodeProcess(pi.hProcess, &exitCode);
    CloseHandle(pi.hThread);
    CloseHandle(pi.hProcess);

    if (ReadCurrentSnapshot(gLaunchDir, gAfterSnap, 512) && !WEqual(gSnapName, gAfterSnap)) {
        DeleteTreeBestEffort(gSnapDir, 0);
    }

    return (UINT)exitCode;
}

#ifdef ALVOR_TRAMPOLINE_WINDOWS
void WINAPI wWinMainCRTStartup(void) { ExitProcess(RunTrampoline()); }
#else
void wmainCRTStartup(void) { ExitProcess(RunTrampoline()); }
#endif
