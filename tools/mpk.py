"""Offline, standard (single-bank) N64 Controller Pak filesystems."""
from dataclasses import dataclass
from hashlib import sha256
import struct

PAGE, FIRST, END, FREE, SLOTS = 256, 5, 1, 3, 16
SIZE = 128 * PAGE
CAPACITY = 128 - FIRST
MAGIC = b"CPAKNOTE\x01"


def require(condition, message):
    if not condition:
        raise ValueError(message)


def identity(header):
    # Both codes, all four extension bytes and all sixteen name bytes.
    return header[:6] + header[12:]


def check_entry(header):
    require(len(header) == 32 and any(header[:4]) and any(header[4:6]),
            "missing game or company code")
    require(5 <= int.from_bytes(header[6:8], "big") < 128, "invalid starting page")
    require(header[8] & 2, "incomplete note (occupied bit clear)")


@dataclass(frozen=True)
class Note:
    header: bytes
    data: bytes

    def __post_init__(self):
        check_entry(self.header)
        require(0 < len(self.data) <= CAPACITY * PAGE and len(self.data) % PAGE == 0,
                "invalid note length")

    @property
    def pages(self):
        return len(self.data) // PAGE

    @property
    def key(self):
        return identity(self.header)

    @property
    def game(self):
        return self.header[:6].hex().upper()

    def encode(self):
        body = MAGIC + self.header + self.data
        return body + sha256(body).digest()

    @classmethod
    def decode(cls, raw):
        body = raw[:-32]
        require(body.startswith(MAGIC) and sha256(body).digest() == raw[-32:],
                "invalid note format or checksum")
        return cls(body[len(MAGIC):len(MAGIC)+32], body[len(MAGIC)+32:])


def parse(raw):
    require(len(raw) == SIZE, "expected one 32 KiB image")
    raw = bytes(raw)
    block = raw[32:64]
    require(all(raw[i:i+32] == block for i in (96, 128, 192)), "ID copies disagree")
    checksum = sum(struct.unpack(">14H", block[:28])) & 65535
    require(struct.unpack(">HH", block[28:]) == (checksum, (0xfff2-checksum) & 65535),
            "invalid pack ID checksum")
    require(block[25] & 1 and block[26] == 1, "expected a formatted single-bank ID")
    table = raw[256:512]
    require(table == raw[512:768], "allocation copies disagree")
    require(table[1] == sum(table[10:]) % 256, "invalid allocation checksum")
    links = struct.unpack(">128H", table)
    used, keys, notes = set(), set(), {}
    for slot in range(1, SLOTS+1):
        pos = 768 + (slot-1)*32
        entry = raw[pos:pos+32]
        if not any(entry):
            continue
        try:
            check_entry(entry)
            require(identity(entry) not in keys, "duplicate note identity")
            keys.add(identity(entry))
            page = entry[7]
            chunks = []
            while page != END:
                require(FIRST <= page < 128, f"invalid page link {page}")
                require(page not in used, f"cycle or shared page {page}")
                used.add(page)
                chunks.append(raw[page*PAGE:(page+1)*PAGE])
                page = links[page]
            notes[slot] = Note(entry, b"".join(chunks))
        except ValueError as error:
            raise ValueError(f"slot {slot}: {error}") from error
    for page in range(FIRST, 128):
        require(page in used or links[page] == FREE, f"orphan or invalid page {page}")
    return notes


def insert(raw, note):
    notes = parse(raw)
    require(all(n.key != note.key for n in notes.values()), "duplicate note identity")
    require(len(notes) < SLOTS, "directory full")
    links = struct.unpack(">128H", raw[256:512])
    free = [p for p in range(FIRST, 128) if links[p] == FREE]
    require(len(free) >= note.pages, "insufficient free pages")
    first = note.header[7]
    if first in free:
        free.remove(first)
        free.insert(0, first)
    chain = free[:note.pages]
    result = bytearray(raw)
    slot = next(s for s in range(1, SLOTS+1) if s not in notes)
    pos = 768 + (slot-1)*32
    result[pos:pos+32] = note.header
    result[pos+7] = chain[0]
    for i, (page, link) in enumerate(zip(chain, chain[1:]+[END])):
        struct.pack_into(">H", result, 256+2*page, link)
        result[page*PAGE:(page+1)*PAGE] = note.data[i*PAGE:(i+1)*PAGE]
    result[257] = sum(result[266:512]) % 256
    result[512:768] = result[256:512]
    rebuilt = bytes(result)
    notes[slot] = Note(rebuilt[pos:pos+32], note.data)
    require(parse(rebuilt) == notes, "reconstruction check failed")
    return rebuilt
