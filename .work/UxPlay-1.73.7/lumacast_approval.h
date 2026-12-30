// LumaCast Windows admission dialog. GPL-3.0-or-later.
#pragma once
#include <windows.h>
#include <cstdlib>
#include <cstdio>

// Offsets 0,4,8,12 = rotation, pending request, signed response, sequence.
// Only the worker publishes requests. A late reply cannot admit a later sender.
static bool lumacast_approve(const char *name, const char *model) {
    const char *channel = std::getenv("LUMACAST_ROTATION");
    if (!channel || !*channel) return false;
    const DWORD access = FILE_MAP_READ | FILE_MAP_WRITE;
    HANDLE map = OpenFileMappingA(access, FALSE, channel);
    if (!map) return false;
    LONG *slot = static_cast<LONG *>(MapViewOfFile(map, access, 0, 0, 512));
    CloseHandle(map);
    if (!slot) return false;
    bool accepted = false;
    if (InterlockedCompareExchange(slot + 1, -1, 0) == 0) {
        LONG id = InterlockedIncrement(slot + 3);
        InterlockedExchange(slot + 2, 0);
        char *data = reinterpret_cast<char *>(slot);
        std::snprintf(data + 16, 200, "%.199s", name ? name : "");
        std::snprintf(data + 256, 200, "%.199s", model ? model : "");
        InterlockedExchange(slot + 1, id);
        DWORD start = GetTickCount();
        while (id > 0 && GetTickCount() - start < 15000) {
            if (InterlockedCompareExchange(slot + 1, 0, 0) != id) break;
            LONG reply = InterlockedCompareExchange(slot + 2, 0, 0);
            if (reply == id || reply == -id) {
                accepted = reply == id;
                break;
            }
            Sleep(25);
        }
        InterlockedCompareExchange(slot + 1, 0, id);
    }
    UnmapViewOfFile(slot);
    return accepted;
}
