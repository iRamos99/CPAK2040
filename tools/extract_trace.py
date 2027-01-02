"""Copy a verified CPAKTRACE file into a new local directory and decode it."""
import argparse
import csv
import hashlib
import json
from pathlib import Path
import struct
import tempfile
import zlib

WORDS = 15360
SIZE = 256 + 8 * WORDS
MASK = 0x1C7FFFFF
TICK_NS = 8
BANK_TICK_NS = 128


def require(condition, reason):
    if not condition:
        raise ValueError(reason)


def decode(raw):
    require(len(raw) == SIZE, "Wrong TRACE.BIN length")
    require(zlib.crc32(raw[:252]) == struct.unpack_from("<I", raw, 252)[0],
            "Invalid header checksum")
    magic, board, hz, cycles, count, a, b, ca, cb = struct.unpack_from("<8s8s7I", raw)
    require(magic in (b"CPAKTR01", b"CPAKTR02", b"CPAKTR03") and
            (hz, cycles, count) == (250000000, 32 if magic == b"CPAKTR03" else 2, WORDS),
            "Unknown capture format")
    require(not any(raw[44:252]) and a < 16 and b < 16 and not (a and b),
            "Invalid status or reserved bytes")
    windows = {}
    for i, (name, status, crc) in enumerate((("OE", a, ca), ("WE", b, cb))):
        start = 256 + 4 * WORDS * i
        data = raw[start:start + 4 * WORDS]
        require(zlib.crc32(data) == crc, name + " checksum mismatch")
        samples = [v for v, in struct.iter_unpack("<I", data)]
        require(all((v & ~MASK) == 0 for v in samples), "Unexpected GPIO bits")
        if status:
            require(not any(samples), "Invalid window contains data")
        if magic == b"CPAKTR02":
            require(not any(samples[8192:]), "Unexpected padding")
            action = ("Retry", "Repair")[i]
            for k in range(2):
                part = samples[k*4096:(k+1)*4096]
                label = action + ("_selected" if k else "_first")
                if status or (k and not any(part)):
                    windows[label] = (status or 1, [])
                    continue
                require(any(trigger_edges(part, k)), "Missing prompt edge")
                windows[label] = (0, part)
        else:
            windows[name] = (status, samples)
    return board.hex().upper(), windows


def trigger_edges(s, selected):
    for i in range(895, 1152):
        low = ~(s[i] | s[i+1])
        if selected:
            if s[i-1] & low & (1 << 28) and low & (1 << 26):
                yield i
        elif s[i-1] & low & (3 << 27):
            yield i


def high_write_runs(samples, tick_ns):
    """Describe observed write pulses without naming the kind of request."""
    gp26, oe, we = 1 << 26, 1 << 27, 1 << 28
    runs, start, run = [], None, None
    for i in range(1, len(samples)):
        if not (samples[i - 1] ^ samples[i]) & we:
            continue
        if not samples[i] & we:
            start = i
            continue
        if start is None:
            continue
        pins = samples[start]
        if (i - start < 2 or (pins & (gp26 | oe)) != (gp26 | oe) or
                any(sample != pins for sample in samples[start:i])):
            run, start = None, None
            continue
        address, data = pins & 0x7fff, (pins >> 15) & 255
        if run is None or data != run["sampled_data"] or address != run["last_address"] + 1:
            run = {"first_ns": start * tick_ns, "first_address": address,
                   "sampled_data": data, "complete_pulses": 0}
            runs.append(run)
        run["last_address"] = address
        run["complete_pulses"] += 1
        start = None
    return runs


def describe(samples, tick_ns=TICK_NS):
    info = {"WE_falls_GP26_low_ns": [i*tick_ns for i in range(1,len(samples)-1)
             if samples[i-1] & (1<<28) and not (samples[i] | samples[i+1]) & (5<<26)],
            "WE_GP26_high_runs": high_write_runs(samples, tick_ns),
            "WE_low_at_window_start": not bool(samples[0] & (1 << 28)),
            "select_transitions": sum(bool((x ^ y) & (1 << 26))
                                      for x, y in zip(samples, samples[1:])),
            "address_changes": sum(bool((x ^ y) & 32767)
                                   for x, y in zip(samples, samples[1:]))}
    for name, mask in (("OE", 1 << 27), ("WE", 1 << 28)):
        widths, start = [], None
        for i in range(1, len(samples)):
            if (samples[i-1] ^ samples[i]) & mask:
                if not samples[i] & mask:
                    start = i
                elif start is not None:
                    widths.append((i-start) * tick_ns)
                    start = None
        info[name] = {"complete_low_pulses": len(widths),
                      "min_ns": min(widths, default=None), "max_ns": max(widths, default=None)}
    return info


def export_window(folder, name, samples, tick_ns=TICK_NS):
    # Separate time origins. The trigger/rearm interval is unknown.
    with (folder / (name+".csv")).open("x", newline="") as csvfile, \
            (folder / (name+".vcd")).open("x", encoding="ascii") as wave:
        rows = csv.writer(csvfile)
        rows.writerow(["ns", "A_hex", "D_pins_hex", "GP26", "OE_n", "WE_n"])
        wave.write("$timescale 1ns $end\n$scope module pak $end\n")
        fields = (("A", 15), ("D_pins", 8), ("GP26", 1), ("OE_n", 1), ("WE_n", 1))
        for j, (signal, width) in enumerate(fields):
            wave.write(f"$var wire {width} {chr(97+j)} {signal} $end\n")
        wave.write("$upscope $end\n$enddefinitions $end\n")
        previous = None
        for i, pins in enumerate(samples):
            addr, data = pins & 32767, pins >> 15 & 255
            values = (addr, data, pins >> 26 & 1, pins >> 27 & 1, pins >> 28 & 1)
            rows.writerow([i*tick_ns, f"{addr:04X}", f"{data:02X}", *values[2:]])
            if values != previous:
                wave.write(f"#{i*tick_ns}\n")
                for j, value in enumerate(values):
                    if previous is None or previous[j] != value:
                        width = fields[j][1]
                        wave.write((f"b{value:0{width}b} " if width > 1 else str(value))
                                   + chr(97+j) + "\n")
                previous = values
        wave.write(f"#{len(samples)*tick_ns}\n")


def extract(source, parent):
    path = source / "TRACE.BIN" if source.is_dir() else source
    if not path.exists() and (path.parent / "STATUS.TXT").is_file():
        raise ValueError((path.parent / "STATUS.TXT").read_text()[:200].strip())
    require(path.stat().st_size == SIZE, "Unexpected file size")
    raw = path.read_bytes()
    board, windows = decode(raw)
    tick_ns = BANK_TICK_NS if raw[:8] == b"CPAKTR03" else TICK_NS
    require(raw == path.read_bytes(), "Capture changed during extraction")
    parent.mkdir(parents=True, exist_ok=True)
    folder = Path(tempfile.mkdtemp(prefix=f"Trace-{board}-", dir=parent))
    copy = folder / "TRACE.BIN"
    copy.write_bytes(raw)
    require(copy.read_bytes() == raw, "Local readback failed")
    report = {"board": board, "sha256": hashlib.sha256(raw).hexdigest(),
              "nominal_sample_ns": tick_ns, "independent_windows": True}
    for name, (status, samples) in windows.items():
        if status:
            report[name] = {"invalid": [reason for bit, reason in
                enumerate(("timeout", "FIFO stall", "DMA error", "short transfer")) if status & (1 << bit)]}
        else:
            export_window(folder, name, samples, tick_ns)
            report[name] = describe(samples, tick_ns)
            if raw[:8] == b"CPAKTR02":
                report[name]["edge_ns"] = tick_ns * next(trigger_edges(samples, name.endswith("_selected")))
    data = {key: [s, report[key].get("edge_ns", 0)] for key, (err, s) in windows.items() if not err}
    template = Path(__file__).with_name("trace_view.html").read_text(encoding="utf8")
    (folder / "viewer.html").write_text(template.replace("/*DATA*/", json.dumps(data))
                                        .replace("/*TICK_NS*/8", str(tick_ns)), encoding="utf8")
    (folder / "summary.json").write_text(json.dumps(report, indent=2)+"\n", encoding="ascii")
    return folder, report


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path, help="CPAKTRACE drive root or local TRACE.BIN")
    parser.add_argument("--out", type=Path, default=Path(".build/traces"))
    parser.add_argument("--token", type=Path)
    args = parser.parse_args()
    try:
        if args.token:
            raw = args.source.read_bytes()
            decode(raw)
            args.token.write_text("static const uint8_t archived[256]={" +
                                  ",".join(map(str, raw[:256])) + "};\n", encoding="ascii")
            raise SystemExit(0)
        dest, details = extract(args.source, args.out)
    except (OSError, ValueError) as exc:
        parser.error(str(exc))
    print(json.dumps(details, indent=2))
    print("Verified local copy:", dest)
    if any(isinstance(v, dict) and "invalid" in v for v in details.values()):
        print("PARTIAL: only valid windows were exported.")
