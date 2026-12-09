// On-screen notification shown when the keyboard/mouse profile changes.
// A small always-on-top window that never takes focus and lets clicks pass
// through. It runs its own thread with a message loop; Show() is safe to call
// from the emulator's main loop.
#pragma once
#include <Windows.h>
#include <string>
#include <thread>
#include <mutex>

namespace ProfileOverlay {

static HWND g_hwnd = NULL;
static HFONT g_font = NULL;
static std::mutex g_mutex;
static std::string g_text;
static UINT g_durationMs = 1500;
static int g_dpi = 96;
static HANDLE g_ready = NULL;

static const UINT WM_OVERLAY_SHOW = WM_APP + 1;
static const UINT_PTR TIMER_HIDE = 1;

inline int Scale(int value) { return MulDiv(value, g_dpi, 96); }

inline std::string CurrentText() {
	std::lock_guard<std::mutex> lock(g_mutex);
	return g_text;
}

inline LRESULT CALLBACK WndProc(HWND hwnd, UINT msg, WPARAM wParam, LPARAM lParam) {
	switch (msg) {
	case WM_OVERLAY_SHOW: {
		std::string text = CurrentText();

		HDC hdc = GetDC(hwnd);
		HFONT oldFont = (HFONT)SelectObject(hdc, g_font);
		RECT textRect = { 0, 0, 0, 0 };
		DrawTextA(hdc, text.c_str(), -1, &textRect, DT_CALCRECT | DT_SINGLELINE | DT_NOPREFIX);
		SelectObject(hdc, oldFont);
		ReleaseDC(hwnd, hdc);

		int width = (textRect.right - textRect.left) + Scale(56);
		int height = (textRect.bottom - textRect.top) + Scale(28);

		// Show it on the monitor the user is looking at (the foreground window's).
		HWND foreground = GetForegroundWindow();
		HMONITOR monitor = MonitorFromWindow(foreground ? foreground : hwnd, MONITOR_DEFAULTTOPRIMARY);
		MONITORINFO mi = { sizeof(mi) };
		GetMonitorInfo(monitor, &mi);
		int monitorWidth = mi.rcMonitor.right - mi.rcMonitor.left;
		int monitorHeight = mi.rcMonitor.bottom - mi.rcMonitor.top;
		int x = mi.rcMonitor.left + (monitorWidth - width) / 2;
		int y = mi.rcMonitor.top + monitorHeight / 12;

		HRGN region = CreateRoundRectRgn(0, 0, width + 1, height + 1, Scale(20), Scale(20));
		SetWindowRgn(hwnd, region, FALSE); // the window owns the region from now on

		SetWindowPos(hwnd, HWND_TOPMOST, x, y, width, height, SWP_NOACTIVATE | SWP_SHOWWINDOW);
		InvalidateRect(hwnd, NULL, TRUE);
		UpdateWindow(hwnd);

		KillTimer(hwnd, TIMER_HIDE);
		SetTimer(hwnd, TIMER_HIDE, g_durationMs, NULL);
		return 0;
	}
	case WM_TIMER:
		if (wParam == TIMER_HIDE) {
			KillTimer(hwnd, TIMER_HIDE);
			ShowWindow(hwnd, SW_HIDE);
		}
		return 0;
	case WM_ERASEBKGND:
		return 1;
	case WM_PAINT: {
		PAINTSTRUCT ps;
		HDC hdc = BeginPaint(hwnd, &ps);
		RECT rect;
		GetClientRect(hwnd, &rect);

		HBRUSH background = CreateSolidBrush(RGB(24, 24, 30));
		FillRect(hdc, &rect, background);
		DeleteObject(background);

		std::string text = CurrentText();
		SetBkMode(hdc, TRANSPARENT);
		SetTextColor(hdc, RGB(255, 255, 255));
		HFONT oldFont = (HFONT)SelectObject(hdc, g_font);
		DrawTextA(hdc, text.c_str(), -1, &rect, DT_CENTER | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX);
		SelectObject(hdc, oldFont);

		EndPaint(hwnd, &ps);
		return 0;
	}
	case WM_NCHITTEST:
		return HTTRANSPARENT;
	case WM_MOUSEACTIVATE:
		return MA_NOACTIVATE;
	}
	return DefWindowProcA(hwnd, msg, wParam, lParam);
}

inline void ThreadProc() {
	// Make only this thread DPI aware, so the text is sharp on scaled displays
	// without changing how the emulator measures the screen for the mouse.
	typedef DPI_AWARENESS_CONTEXT(WINAPI *SetThreadDpiAwarenessContextFn)(DPI_AWARENESS_CONTEXT);
	HMODULE user32 = GetModuleHandleA("user32.dll");
	SetThreadDpiAwarenessContextFn setThreadDpi = user32 ?
		(SetThreadDpiAwarenessContextFn)GetProcAddress(user32, "SetThreadDpiAwarenessContext") : NULL;
	if (setThreadDpi) setThreadDpi(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);

	HDC screen = GetDC(NULL);
	g_dpi = GetDeviceCaps(screen, LOGPIXELSY);
	ReleaseDC(NULL, screen);
	if (g_dpi <= 0) g_dpi = 96;

	HINSTANCE instance = GetModuleHandleA(NULL);
	WNDCLASSEXA wc = { sizeof(wc) };
	wc.lpfnWndProc = WndProc;
	wc.hInstance = instance;
	wc.lpszClassName = "DS4EmulatorProfileOverlay";
	RegisterClassExA(&wc);

	g_font = CreateFontA(-Scale(26), 0, 0, 0, FW_SEMIBOLD, FALSE, FALSE, FALSE, DEFAULT_CHARSET,
		OUT_DEFAULT_PRECIS, CLIP_DEFAULT_PRECIS, CLEARTYPE_QUALITY, DEFAULT_PITCH | FF_SWISS, "Segoe UI");

	g_hwnd = CreateWindowExA(
		WS_EX_TOPMOST | WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE,
		wc.lpszClassName, "", WS_POPUP, 0, 0, 10, 10, NULL, NULL, instance, NULL);
	if (g_hwnd) SetLayeredWindowAttributes(g_hwnd, 0, 235, LWA_ALPHA);

	SetEvent(g_ready);

	MSG msg;
	while (GetMessageA(&msg, NULL, 0, 0) > 0) {
		TranslateMessage(&msg);
		DispatchMessageA(&msg);
	}
}

inline void Init(UINT durationMs) {
	if (g_ready != NULL) return;
	g_durationMs = durationMs > 0 ? durationMs : 1500;
	g_ready = CreateEventA(NULL, TRUE, FALSE, NULL);
	std::thread(ThreadProc).detach();
	WaitForSingleObject(g_ready, 2000);
}

inline void SetDuration(UINT durationMs) {
	g_durationMs = durationMs > 0 ? durationMs : 1500;
}

inline void Show(const std::string &text) {
	if (g_hwnd == NULL) return;
	{
		std::lock_guard<std::mutex> lock(g_mutex);
		g_text = text;
	}
	PostMessageA(g_hwnd, WM_OVERLAY_SHOW, 0, 0);
}

} // namespace ProfileOverlay
