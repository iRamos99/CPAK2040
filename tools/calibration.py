"""Summarize complete Phase 5B.4 captures from PowerShell Tee-Object."""
import sys
from pathlib import Path
from statistics import median


def read(path):
    raw = Path(path).read_bytes()
    lines = raw.decode("utf-16" if raw.startswith(b"\xff\xfe") else "utf-8-sig").splitlines()
    if not lines or lines[-1] != "DONE CAL PASS" or not lines[0].startswith("CPAK-MASTER-3 "):
        raise ValueError(f"{path}: missing ID or incomplete run")
    rows = {}
    for line in lines:
        if not line.startswith("CAL "):
            continue
        _, index, value, *fields = line.split()
        k = int(index), value
        numbers = list(map(int, fields))
        if k in rows or len(numbers) != 24 or any(x % 16 or not 0 <= x < 8192 for x in numbers):
            raise ValueError(f"{path}: malformed timing row")
        if any(abs(b-a-256) > 32 for a, b in zip(numbers[:8], numbers[8:16])):
            raise ValueError(f"{path}: offset check failed")
        rows[k] = numbers
    if set(rows) != {(i, v) for i in range(32) for v in ("00", "FF")}:
        raise ValueError(f"{path}: incomplete trial set")
    return lines[0], rows


def describe(values):
    return f"{min(values)}/{median(values):g}/{max(values)}"


def main(paths):
    runs = [read(path) for path in paths]
    if len({key for key, _ in runs}) != 1:
        raise ValueError("Expected captures from one tester")
    print(runs[0][0], len(runs)*32, "trials per polarity, ns min/median/max")
    for v in ("00", "FF"):
        rows = [row for _, run in runs for (_, value), row in run.items() if value == v]
        print(v, "local, emulator, paired difference, injected delay, local/emulator >768 counts")
        for bit in range(8):
            a, b, c = zip(*[r[bit::8] for r in rows])
            print(f"D{bit}", describe(a), describe(c),
                  describe([z-x for x, z in zip(a, c)]),
                  describe([y-x for x, y in zip(a, b)]),
                  sum(x > 768 for x in a), sum(z > 768 for z in c))


if __name__ == "__main__":
    main(sys.argv[1:])
