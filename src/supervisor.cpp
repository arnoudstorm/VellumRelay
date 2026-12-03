// SPDX-License-Identifier: GPL-3.0-or-later
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <psapi.h>
#include <algorithm>
#include <cstdio>
#include <cwchar>
#include <string>
#include <vector>

namespace {
constexpr unsigned long long mib = 1024 * 1024;
constexpr DWORD guard_exit = 0x4d454d01;

struct Handle {
    HANDLE value;
    explicit Handle(HANDLE value = nullptr) : value(value) {}
    ~Handle() { if (value) CloseHandle(value); }
    Handle(const Handle&) = delete;
    Handle& operator=(const Handle&) = delete;
    operator HANDLE() const { return value; }
};

struct Memory {
    unsigned long long available, commit, limit;
};

bool sample(Memory& result) {
    MEMORYSTATUSEX physical{};
    physical.dwLength = sizeof(physical);
    PERFORMANCE_INFORMATION commit{};
    commit.cb = sizeof(commit);
    if (!GlobalMemoryStatusEx(&physical) || !GetPerformanceInfo(&commit, sizeof(commit))) return false;
    result = {physical.ullAvailPhys / mib,
              commit.CommitTotal * commit.PageSize / mib,
              commit.CommitLimit * commit.PageSize / mib};
    return true;
}

const char* guard(Memory current, unsigned long long prior, bool adaptive) {
    if (current.available < 1024) return "physical_floor";
    if (current.limit <= current.commit || current.limit - current.commit < 512) return "commit_floor";
    if (adaptive && current.available < 2304 && prior > current.available + 512) return "rapid_physical_drop";
    return nullptr;
}

bool save(const std::wstring& path, const char* content) {
    auto temp = path + L".tmp";
    FILE* file = nullptr;
    if (_wfopen_s(&file, temp.c_str(), L"wb")) return false;
    bool ok = std::fputs(content, file) >= 0;
    const bool closed = std::fclose(file) == 0;
    return ok && closed && MoveFileExW(temp.c_str(), path.c_str(), MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH);
}

void record(const std::wstring& path, const char* reason, DWORD code, ULONGLONG elapsed,
            Memory mem, Memory start, unsigned long long min_available, unsigned long long peak_commit,
            unsigned long long min_headroom, unsigned long long private_peak, unsigned long long working_peak) {
    char content[2048]{};
    std::snprintf(content, sizeof(content),
        "reason=%s\nexit_code=%lu\nelapsed_ms=%llu\navailable_mib=%llu\nstart_available_mib=%llu\nmin_available_mib=%llu\n"
        "commit_mib=%llu\ncommit_peak_mib=%llu\ncommit_limit_mib=%llu\nmin_commit_headroom_mib=%llu\n"
        "root_private_peak_mib=%llu\nroot_working_set_peak_mib=%llu\n",
        reason, code, elapsed, mem.available, start.available, min_available, mem.commit, peak_commit,
        mem.limit, min_headroom, private_peak, working_peak);
    save(path, content);
}

int watch(const std::wstring& directory, const std::wstring& executable, const wchar_t* arguments,
          const wchar_t* working, bool adaptive) {
    const auto start = GetTickCount64();
    const auto result = directory + L"\\session.txt";
    Memory memory{};
    auto fail = [&](const char* reason, DWORD error) {
        record(result, reason, error, GetTickCount64() - start, memory, memory,
               memory.available, memory.commit, 0, 0, 0);
        return 2;
    };
    if (!sample(memory)) return fail("memory_unavailable", GetLastError());
    if (memory.available < 1536 || guard(memory, memory.available, false)) return fail("memory_start_block", 0);
    const Memory baseline = memory;
    Handle job(CreateJobObjectW(nullptr, nullptr));
    JOBOBJECT_EXTENDED_LIMIT_INFORMATION limits{};
    limits.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
    if (!job || !SetInformationJobObject(job, JobObjectExtendedLimitInformation, &limits, sizeof(limits)))
        return fail("job_create_failed", GetLastError());
    PROCESS_INFORMATION process{};
    STARTUPINFOW startup{};
    startup.cb = sizeof(startup);
    std::wstring command = L"\"" + executable + L"\" " + arguments;
    if (!CreateProcessW(executable.c_str(), &command[0], nullptr, nullptr, FALSE, CREATE_SUSPENDED,
                       nullptr, working, &startup, &process))
        return fail("launch_failed", GetLastError());
    Handle root(process.hProcess), thread(process.hThread);
    if (!AssignProcessToJobObject(job, root)) {
        const auto error = GetLastError();
        TerminateProcess(root, guard_exit);
        return fail("job_attach_failed", error);
    }
    if (ResumeThread(thread) == static_cast<DWORD>(-1)) return fail("launch_failed", GetLastError());

    const char* reason = "exited";
    DWORD code = 0;
    unsigned long long private_peak = 0, working_peak = 0;
    auto min_available = memory.available;
    auto peak_commit = memory.commit;
    auto min_headroom = memory.limit - memory.commit;
    std::vector<unsigned long long> samples(9, memory.available);
    unsigned tick = 0;
    for (;;) {
        const auto now = GetTickCount64();
        bool have_memory = sample(memory);
        if (have_memory) {
            min_available = std::min(min_available, memory.available);
            peak_commit = std::max(peak_commit, memory.commit);
            min_headroom = std::min(min_headroom, memory.limit > memory.commit ? memory.limit - memory.commit : 0ULL);
        }
        PROCESS_MEMORY_COUNTERS_EX usage{};
        if (GetProcessMemoryInfo(root, reinterpret_cast<PROCESS_MEMORY_COUNTERS*>(&usage), sizeof(usage))) {
            private_peak = std::max(private_peak, usage.PrivateUsage / mib);
            working_peak = std::max(working_peak, usage.PeakWorkingSetSize / mib);
        }
        JOBOBJECT_BASIC_ACCOUNTING_INFORMATION accounting{};
        if (!QueryInformationJobObject(job, JobObjectBasicAccountingInformation, &accounting, sizeof(accounting), nullptr)) {
            code = GetLastError();
            reason = "job_query_failed";
            break;
        }
        bool root_finished = WaitForSingleObject(root, 0) == WAIT_OBJECT_0;
        if (root_finished && accounting.ActiveProcesses == 0) {
            GetExitCodeProcess(root, &code);
            reason = code ? "application_error" : "exited";
            break;
        }
        const wchar_t* stop = L"\\stop.request";
        const char* pressure = have_memory ? guard(memory, samples[tick % samples.size()], adaptive) : "memory_unavailable";
        if (pressure || GetFileAttributesW((directory + stop).c_str()) != INVALID_FILE_ATTRIBUTES) {
            reason = pressure ? pressure : "user_stop";
            TerminateJobObject(job, guard_exit);
            WaitForSingleObject(root, 2000);
            GetExitCodeProcess(root, &code);
            break;
        }
        samples[tick % samples.size()] = memory.available;
        if (tick++ % 4 == 0) record(directory + L"\\status.txt", "running", 0, now - start,
                                   memory, baseline, min_available, peak_commit, min_headroom, private_peak, working_peak);
        if (root_finished) Sleep(250);
        else WaitForSingleObject(root, 250);
    }
    record(result, reason, code, GetTickCount64() - start, memory, baseline,
           min_available, peak_commit, min_headroom, private_peak, working_peak);
    return 0;
}

int self_test() {
    if (guard({4096, 2048, 8192}, 4096, false)) return 1;
    if (std::string(guard({900, 2048, 8192}, 1200, false)) != "physical_floor") return 2;
    if (std::string(guard({4000, 8000, 8192}, 4000, false)) != "commit_floor") return 3;
    if (guard({2000, 1000, 7000}, 3000, false)) return 4;
    if (std::string(guard({2000, 1000, 7000}, 3000, true)) != "rapid_physical_drop") return 5;
    return 0;
}
}

int wmain(int argc, wchar_t** argv) {
    if (argc == 2 && !std::wcscmp(argv[1], L"--self-test")) return self_test();
    if (argc != 6 || (std::wcscmp(argv[5], L"standard") && std::wcscmp(argv[5], L"adaptive"))) return 1;
    return watch(argv[1], argv[2], argv[3], argv[4], !std::wcscmp(argv[5], L"adaptive"));
}
