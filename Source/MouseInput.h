#pragma once
// Raw mouse input (true sensor counts, no Windows pointer acceleration) collected on a background
// thread, plus a time-based smoother that turns counts into a stable stick deflection.
#include <windows.h>
#include <atomic>
#include <thread>
#include <cmath>

namespace MouseInput {

static std::atomic<long> g_dx(0), g_dy(0);
static std::atomic<bool> g_ok(false);

inline LRESULT CALLBACK WndProc(HWND hwnd, UINT msg, WPARAM wParam, LPARAM lParam) {
	if (msg == WM_INPUT) {
		RAWINPUT ri;
		UINT size = sizeof(ri);
		if (GetRawInputData((HRAWINPUT)lParam, RID_INPUT, &ri, &size, sizeof(RAWINPUTHEADER)) != (UINT)-1 &&
			ri.header.dwType == RIM_TYPEMOUSE && !(ri.data.mouse.usFlags & MOUSE_MOVE_ABSOLUTE)) {
			g_dx += ri.data.mouse.lLastX;
			g_dy += ri.data.mouse.lLastY;
		}
	}
	return DefWindowProcA(hwnd, msg, wParam, lParam);
}

inline void ThreadProc(HANDLE ready) {
	HINSTANCE instance = GetModuleHandleA(NULL);
	WNDCLASSEXA wc = { sizeof(wc) };
	wc.lpfnWndProc = WndProc;
	wc.hInstance = instance;
	wc.lpszClassName = "DS4EmulatorRawMouse";
	RegisterClassExA(&wc);
	HWND hwnd = CreateWindowExA(0, wc.lpszClassName, "", 0, 0, 0, 0, 0, HWND_MESSAGE, NULL, instance, NULL);

	RAWINPUTDEVICE rid = { 0x01, 0x02, RIDEV_INPUTSINK, hwnd }; // generic desktop / mouse, also when not focused
	g_ok = hwnd != NULL && RegisterRawInputDevices(&rid, 1, sizeof(rid));
	SetEvent(ready);
	if (!g_ok) return;

	MSG msg;
	while (GetMessageA(&msg, NULL, 0, 0) > 0)
		DispatchMessageA(&msg);
}

// Starts the raw input thread once. Returns false if raw input is unavailable.
inline bool Init() {
	static bool started = false;
	if (!started) {
		started = true;
		HANDLE ready = CreateEventA(NULL, TRUE, FALSE, NULL);
		std::thread(ThreadProc, ready).detach();
		WaitForSingleObject(ready, 2000);
		CloseHandle(ready);
	}
	return g_ok;
}

// Takes the counts accumulated since the last call.
inline void Take(long &dx, long &dy) {
	dx = g_dx.exchange(0);
	dy = g_dy.exchange(0);
}

// Exponential smoothing of mouse velocity (counts per millisecond), independent of the loop rate.
struct Smoother {
	double vx = 0, vy = 0;
	LARGE_INTEGER last = { 0 };
	LARGE_INTEGER freq = { 0 };

	void Reset() { vx = vy = 0; last.QuadPart = 0; }

	// Returns elapsed ms and updates the velocity with the given counts.
	void Update(long dx, long dy, double tauMs) {
		if (freq.QuadPart == 0) QueryPerformanceFrequency(&freq);
		LARGE_INTEGER now;
		QueryPerformanceCounter(&now);
		if (last.QuadPart == 0) { last = now; return; }
		double dt = (double)(now.QuadPart - last.QuadPart) * 1000.0 / (double)freq.QuadPart;
		last = now;
		if (dt <= 0) return;
		if (dt > 100) dt = 100; // after a pause, don't treat old counts as a huge spike
		double ix = dx / dt, iy = dy / dt; // instantaneous velocity
		double a = tauMs <= 0 ? 1.0 : 1.0 - std::exp(-dt / tauMs);
		vx += a * (ix - vx);
		vy += a * (iy - vy);
		if (std::fabs(vx) < 1e-4) vx = 0;
		if (std::fabs(vy) < 1e-4) vy = 0;
	}
};

// Maps a velocity vector to stick bytes (128 = center) with a radial dead zone.
inline void ToStick(double sx, double sy, int deadZone, BYTE &outX, BYTE &outY) {
	double len = std::sqrt(sx * sx + sy * sy);
	if (len < 0.5) { outX = 128; outY = 128; return; }
	double maxLen = 127.0;
	double mag = deadZone + len;
	if (mag > maxLen) mag = maxLen;
	double x = sx / len * mag, y = sy / len * mag;
	int ix = (int)std::lround(128 + x), iy = (int)std::lround(128 + y);
	outX = (BYTE)(ix < 0 ? 0 : ix > 255 ? 255 : ix);
	outY = (BYTE)(iy < 0 ? 0 : iy > 255 ? 255 : iy);
}

} // namespace MouseInput
