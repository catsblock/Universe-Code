# Upstream Rainmeter Attribution

Universe Widgets By CatsBlock is original MIT-licensed software by CatsBlock Corporation.

When interfacing with an installed upstream Rainmeter runtime (`Rainmeter.exe`, reference version **5.0.3 revision 5430**, https://github.com/rainmeter/rainmeter/releases/tag/v5.0.3.5430), Universe Widgets communicates strictly out-of-process via Win32 `WM_COPYDATA` IPC (`DummyRainWClass`). No GPLv2 C++ source code from Rainmeter is compiled into the Universe Widgets executables.

If you redistribute upstream Rainmeter binaries or derived code alongside this repository, you must preserve all upstream Rainmeter attributions and comply with the GNU General Public License v2 located at `third_party/licenses/RAINMETER-GPLv2.txt`.

## Reference Notes

- Rainmeter 5.0.3 targets 64-bit Windows 10 (1903+) and Windows 11.
- Legacy 32-bit Windows compatibility uses the Rainmeter 4.5.x 32-bit release line.
- Official manual: https://docs.rainmeter.net/manual/
