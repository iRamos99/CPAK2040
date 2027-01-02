#include "config.h"
#include <string.h>

enum { GENERATION = 4, MASKS = 8, SELECTED = MASKS + LAYOUT_FOLDERS,
       CRC = CONFIG_PAGE - 4 };
_Static_assert(SELECTED < CRC && LAYOUT_SECTOR % CONFIG_PAGE == 0, "metadata page");

static void put32(uint8_t *p, uint32_t n) {
    for (unsigned i = 0; i < 4; ++i) p[i] = (uint8_t)(n >> (8 * i));
}

static uint32_t get32(const uint8_t *p) {
    uint32_t n = 0;
    for (unsigned i = 0; i < 4; ++i) n |= (uint32_t)p[i] << (8 * i);
    return n;
}

// CRC-32/ISO-HDLC covers all fields and deterministic erased padding.
static uint32_t checksum(const uint8_t *p) {
    uint32_t crc = UINT32_MAX;
    for (unsigned i = 0; i < CRC; ++i) {
        crc ^= p[i];
        for (unsigned bit = 0; bit < 8; ++bit)
            crc = (crc >> 1) ^ ((crc & 1u) ? 0xedb88320u : 0u);
    }
    return ~crc;
}

#ifdef CPAK_USB_LAYOUT
#define encode_page config_encode_page
#else
static
#endif
void encode_page(uint8_t *page, const Configuration *c, unsigned first) {
    memset(page, 0xff, CONFIG_PAGE);
    memcpy(page, first == TOTAL_UNITS ? "LAY\1" : "SEL\1", 4);
    put32(page + GENERATION, c->generation);
    memcpy(page + MASKS, c->layout.starts, LAYOUT_FOLDERS);
    if (first != TOTAL_UNITS) page[SELECTED] = (uint8_t)first;
    put32(page + CRC, checksum(page));
}

static bool matches(const Configuration *a, const Configuration *b) {
    return a->generation == b->generation &&
           !memcmp(a->layout.starts, b->layout.starts, LAYOUT_FOLDERS);
}

ConfigStatus config_load(ConfigIO io, unsigned max_span, Configuration *out) {
    if (!out || !io.read) return RECOVERY;
    *out = (Configuration){0};
    Configuration chosen = {0};
    unsigned copies = 0;
    for (unsigned i = 0; i < 2; ++i) {
        const uint8_t *p = io.read(LAYOUT_BASE + i * LAYOUT_SECTOR);
        if (!p) return RECOVERY;
        if (get32(p + CRC) != checksum(p)) continue;
        // Never fall back to old ownership when a CRC-valid record is
        // unsupported or disagrees with its peer.
        if (memcmp(p, "LAY\1", 4)) return RECOVERY;
        Configuration c = {.generation = get32(p + GENERATION)};
        memcpy(c.layout.starts, p + MASKS, LAYOUT_FOLDERS);
        c.layout.max_span = max_span;
        if (!c.generation || !layout_valid(&c.layout) ||
            (copies && !matches(&chosen, &c))) return RECOVERY;
        chosen = c;
        ++copies;
    }
    *out = chosen;
    return copies == 2 ? MIRRORED : copies == 1 ? DEGRADED : RECOVERY;
}

static bool write_checked(ConfigIO io, uint32_t offset, const uint8_t *page) {
    if (!io.replace || !io.replace(offset, page)) return false;
    const uint8_t *stored = io.read(offset);
    return stored && !memcmp(stored, page, CONFIG_PAGE);
}

bool config_provision(ConfigIO io, const Configuration *approved) {
    if (!approved || !approved->generation || !layout_valid(&approved->layout) ||
        !io.read || !io.replace) return false;
    uint8_t page[CONFIG_PAGE];
    encode_page(page, approved, TOTAL_UNITS);
    // Repair one damaged copy only when the other exactly matches the
    // approved record. Never replace a conflicting checksummed record.
    bool mirror = false, unknown = false;
    for (unsigned i = 0; i < 2; ++i) {
        const uint8_t *p = io.read(LAYOUT_BASE + i * LAYOUT_SECTOR);
        if (!p) return false;
        if (!memcmp(p, page, CONFIG_PAGE)) {
            mirror = true;
            continue;
        }
        if (get32(p + CRC) == checksum(p)) return false;
        // Without a good peer, accept only erased bytes or a programmed
        // prefix of the explicitly supplied image after interruption.
        unsigned j = 0;
        while (j < CONFIG_PAGE && p[j] == page[j]) ++j;
        for (; j < CONFIG_PAGE; ++j)
            if (p[j] != 0xff) unknown = true;
    }
    if (unknown && !mirror) return false;
    for (unsigned i = 0; i < 2; ++i) {
        uint32_t offset = LAYOUT_BASE + i * LAYOUT_SECTOR;
        const uint8_t *p = io.read(offset);
        if (!p || (memcmp(p, page, CONFIG_PAGE) && !write_checked(io, offset, page)))
            return false;
    }
    Configuration stored;
    return config_load(io, approved->layout.max_span, &stored) == MIRRORED &&
           matches(approved, &stored);
}

bool config_current(ConfigIO io, const Configuration *active) {
    Configuration stored;
    return active && config_load(io, active->layout.max_span, &stored) != RECOVERY &&
           matches(&stored, active);
}

bool selection_load(ConfigIO io, const Configuration *active, unsigned *first) {
    if (!first || !config_current(io, active)) return false;
    const uint8_t *p = io.read(SELECTION_BASE);
    if (!p) return false;
    PackSpan owner;
    *first = 0;
    if (!memcmp(p, "SEL\1", 4) && get32(p + CRC) == checksum(p) &&
        get32(p + GENERATION) == active->generation &&
        !memcmp(p + MASKS, active->layout.starts, LAYOUT_FOLDERS) &&
        layout_selection(&active->layout, p[SELECTED], &owner))
        *first = owner.first;
    return true;
}

// Console writes must never use the navigation fallback on invalid metadata.
bool selection_verified(ConfigIO io, const Configuration *active, unsigned *first) {
    if (!selection_load(io,active,first)) return false;
    uint8_t page[CONFIG_PAGE];
    encode_page(page,active,*first);
    const uint8_t *stored=io.read(SELECTION_BASE);
    return stored && !memcmp(page,stored,sizeof page);
}

bool selection_save(ConfigIO io, const Configuration *active, unsigned first) {
    PackSpan owner;
    if (!config_current(io, active) ||
        !layout_selection(&active->layout, first, &owner)) return false;
    uint8_t page[CONFIG_PAGE];
    encode_page(page, active, first);
    return write_checked(io, SELECTION_BASE, page);
}
