#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdlib.h>
#include <wchar.h>
#include <Python.h>

#ifndef PY_ZIP_NAME
#define PY_ZIP_NAME L"python315.zip"
#endif

static void join_path(wchar_t *out, size_t cap, const wchar_t *base, const wchar_t *rel) {
    wcsncpy_s(out, cap, base, _TRUNCATE);
    size_t len = wcslen(out);
    if (len > 0 && out[len - 1] != L'\\' && out[len - 1] != L'/') {
        wcsncat_s(out, cap, L"\\", _TRUNCATE);
    }
    wcsncat_s(out, cap, rel, _TRUNCATE);
}

int WINAPI wWinMain(HINSTANCE hInstance, HINSTANCE hPrevInstance, PWSTR pCmdLine, int nCmdShow) {
    (void)hInstance;
    (void)hPrevInstance;
    (void)pCmdLine;
    (void)nCmdShow;

    wchar_t exe_path[MAX_PATH] = {0};
    DWORD len = GetModuleFileNameW(NULL, exe_path, MAX_PATH);
    if (len == 0 || len >= MAX_PATH) {
        MessageBoxW(NULL, L"Failed to resolve executable path.", L"DeskPad Popup", MB_ICONERROR | MB_OK);
        return 1;
    }

    wchar_t exe_dir[MAX_PATH] = {0};
    wcsncpy_s(exe_dir, MAX_PATH, exe_path, _TRUNCATE);
    wchar_t *last_slash = wcsrchr(exe_dir, L'\\');
    if (last_slash) {
        *last_slash = L'\0';
    }

    wchar_t zip_path[MAX_PATH] = {0};
    wchar_t dlls_path[MAX_PATH] = {0};
    join_path(zip_path, MAX_PATH, exe_dir, PY_ZIP_NAME);
    join_path(dlls_path, MAX_PATH, exe_dir, L"DLLs");

    PyConfig config;
    PyConfig_InitIsolatedConfig(&config);
    config.parse_argv = 0;

    PyStatus status = PyConfig_SetString(&config, &config.program_name, exe_path);
    if (PyStatus_Exception(status)) goto fail;

    status = PyConfig_SetString(&config, &config.home, exe_dir);
    if (PyStatus_Exception(status)) goto fail;

    status = PyConfig_SetArgv(&config, __argc, __wargv);
    if (PyStatus_Exception(status)) goto fail;

    config.module_search_paths_set = 1;
    status = PyWideStringList_Append(&config.module_search_paths, zip_path);
    if (PyStatus_Exception(status)) goto fail;
    status = PyWideStringList_Append(&config.module_search_paths, dlls_path);
    if (PyStatus_Exception(status)) goto fail;

    status = PyConfig_SetString(&config, &config.run_module, L"appcutepy");
    if (PyStatus_Exception(status)) goto fail;

    status = Py_InitializeFromConfig(&config);
    if (PyStatus_Exception(status)) goto fail;

    PyConfig_Clear(&config);
    return Py_RunMain();

fail:
    PyConfig_Clear(&config);
    MessageBoxW(NULL, L"Failed to initialize embedded Python runtime.", L"DeskPad Popup", MB_ICONERROR | MB_OK);
    return 1;
}
