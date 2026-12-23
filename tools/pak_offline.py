"""Inspect backup files, copy individual notes and preview consolidation offline."""
import argparse
import os
from pathlib import Path
import re
import sys

from mpk import CAPACITY, SLOTS, SIZE, Note, insert, parse, require

PACK = re.compile(r"F0[1-5]P0[1-9]")
ALPHABET = ' 0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ!"#' + chr(96) + '*+,-./:=?@'


def offline(path):
    path = Path(path).resolve()
    if os.name == "nt":
        import ctypes
        require(ctypes.windll.kernel32.GetDriveTypeW(path.anchor) == 3,
                "use a local fixed disk for offline files")
    return path


def read(path):
    with offline(path).open("rb") as stream:
        return stream.read(SIZE+1)


def save(path, data):
    # Use the original path for exclusive creation, including dangling symlinks.
    offline(path)
    with open(path, "xb") as stream:
        stream.write(data)
    require(read(path) == data, "output verification failed")


def title(note):
    def decode(raw):
        return "".join(ALPHABET[c-15] if 15 <= c <= 65 else f"[{c:02X}]"
                       for c in raw.split(b"\0")[0])
    name = decode(note.header[16:]) or "(unnamed)"
    ext = decode(note.header[12:16])
    return f"{note.game} {name}" + ("." + ext if ext else "")


def collection(folder):
    paths = {}
    for path in offline(folder).iterdir():
        key = path.stem.upper()
        if path.suffix.lower() == ".mpk" and PACK.fullmatch(key):
            require(key not in paths, f"ambiguous pack {key}")
            paths[key] = path
    require(paths, "no F01P01.MPK through F05P09.MPK files found")
    return sorted(paths.items())


def scan(items):
    packs = {}
    for key, path in items:
        try:
            notes = parse(read(path))
        except (OSError, ValueError) as error:
            print(f"{key} EXCLUDED: {error}")
            continue
        packs[key] = notes
        used = sum(n.pages for n in notes.values())
        print(f"{key}  {used}/{CAPACITY} pages  {len(notes)}/{SLOTS} notes"
              + ("  compatibility" if key.endswith("P09") else ""))
        for slot, note in notes.items():
            print(f"  {slot:02}  {note.pages:3} pages  {title(note)}")
    return packs


def plan(packs, source, locked, allowed, reserve_pages, reserve_slots):
    """Preview moving one pack's notes into the remaining standard packs."""
    require(0 <= reserve_pages <= CAPACITY and 0 <= reserve_slots <= SLOTS,
            "invalid page or slot reserve")
    require(source in packs, "source unavailable")
    require(source not in locked and not source.endswith("P09"), "protected source")
    targets = {key: list(notes.values()) for key, notes in packs.items()
               if key != source and key[:3] == source[:3] and
               not key.endswith("P09") and key not in locked}
    proposals = []
    for slot, note in sorted(packs[source].items(), key=lambda item: -item[1].pages):
        reasons, choices = [], []
        for key, notes in targets.items():
            remaining = CAPACITY - sum(n.pages for n in notes) - note.pages
            if note.game in allowed and key not in allowed[note.game]:
                reason = "compatibility"
            elif any(n.key == note.key for n in notes):
                reason = "duplicate identity"
            elif len(notes)+1+reserve_slots > SLOTS:
                reason = "note limit or reserve"
            elif remaining < reserve_pages:
                reason = "page limit or reserve"
            else:
                choices.append((remaining, key))
                continue
            reasons.append(f"{key} {reason}")
        dest = min(choices)[1] if choices else None
        if dest:
            targets[dest].append(note)
        proposals.append((slot, dest, reasons))
    return proposals


def pack(value):
    require(PACK.fullmatch(value.upper()), f"invalid pack {value}")
    return value.upper()


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="action", required=True)
    show = commands.add_parser("inspect", help="list a pack or backup folder")
    show.add_argument("path", type=Path)
    export = commands.add_parser("export", help="save one directory slot to a new .cpnote")
    export.add_argument("image")
    export.add_argument("slot", type=int, choices=range(1, SLOTS+1))
    export.add_argument("output")
    add = commands.add_parser("import", help="insert a .cpnote into a new copy of an MPK")
    add.add_argument("image")
    add.add_argument("note")
    add.add_argument("output")
    preview = commands.add_parser("plan", help="preview emptying one pack in a backup folder")
    preview.add_argument("folder")
    preview.add_argument("source")
    preview.add_argument("--lock", action="append", default=[], metavar="PACK")
    preview.add_argument("--allow", action="append", default=[], metavar="GAMEHEX=PACK,PACK")
    preview.add_argument("--reserve-pages", type=int, default=0)
    preview.add_argument("--reserve-notes", type=int, default=0)
    args = parser.parse_args(argv)
    if args.action == "inspect":
        path = offline(args.path)
        items = collection(path) if path.is_dir() else [(path.name, path)]
        return int(len(scan(items)) != len(items))
    if args.action == "export":
        notes = parse(read(args.image))
        require(args.slot in notes, "empty directory slot")
        save(args.output, notes[args.slot].encode())
    elif args.action == "import":
        save(args.output, insert(read(args.image), Note.decode(read(args.note))))
    else:
        source = pack(args.source)
        locked = {pack(s) for s in args.lock}
        allowed = {}
        for rule in args.allow:
            game, _, values = rule.upper().partition("=")
            require(re.fullmatch("[0-9A-F]{12}", game) and game not in allowed,
                    "expected one rule per 12-digit game/company code")
            allowed[game] = {pack(s) for s in values.split(",")}
        packs = scan(collection(args.folder))
        require(source in packs, "missing or invalid source")
        require(set(allowed) <= {n.game for n in packs[source].values()}, "unknown source game")
        moves = plan(packs, source, locked, allowed, args.reserve_pages, args.reserve_notes)
        print(f"Preview only: {source} ({len(moves)} notes). No files changed.")
        for slot, dest, reasons in moves:
            note = packs[source][slot]
            print(f"Slot {slot:02} {title(note)} ({note.pages} pages) -> {dest or 'UNPLACED'}")
            if not dest:
                print("  " + ("; ".join(reasons) or "no eligible packs in folder"))
        if any(not dest for _, dest, _ in moves):
            print("Incomplete plan. Keep the source intact.")
            return 1
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except (OSError, ValueError) as error:
        sys.exit(f"Error: {error}")
