#pragma once
#include <stdbool.h>
#include <stdint.h>

// v0.2 host model. Flash addresses here are offsets, not XIP pointers.
enum {
    LAYOUT_FOLDERS = 5, CONFIG_UNITS = 8, COMPAT_PACK = CONFIG_UNITS,
    FOLDER_UNITS = CONFIG_UNITS + 1, TOTAL_UNITS = LAYOUT_FOLDERS * FOLDER_UNITS,
    MODEL_MAX_SPAN = 4, UNIT_BYTES = 32768,
    LAYOUT_FLASH_BYTES = 2 * 1024 * 1024, LAYOUT_SECTOR = 4096,
    UNIT_BASE = LAYOUT_FLASH_BYTES - TOTAL_UNITS * UNIT_BYTES,
    SELECTION_BASE = UNIT_BASE - LAYOUT_SECTOR,
    LAYOUT_BASE = SELECTION_BASE - 2 * LAYOUT_SECTOR
};
_Static_assert(CONFIG_UNITS == 8 && TOTAL_UNITS == 45, "one-byte folder masks");
_Static_assert(UNIT_BYTES % LAYOUT_SECTOR == 0 && LAYOUT_SECTOR % 256 == 0 &&
               LAYOUT_BASE > 0 && LAYOUT_BASE % LAYOUT_SECTOR == 0,
               "unaligned or out-of-range flash layout");

// max_span is a trusted runtime capability, never read from a mask record.
typedef struct {
    uint8_t starts[LAYOUT_FOLDERS];
    unsigned max_span;
} Layout;

// All indices are zero-based. first is global, pack is local (P09 = 8).
typedef struct {
    unsigned folder, pack, first, span;
} PackSpan;

bool layout_valid(const Layout *layout);
bool layout_pack(const Layout *layout, unsigned folder, unsigned pack, PackSpan *out);
// Interior units have an owner, but cannot be selected on their own.
bool layout_owner(const Layout *layout, unsigned unit, PackSpan *out);
bool layout_selection(const Layout *layout, unsigned first, PackSpan *out);
// Logical MPK transfers can span units. Game transfers stay in one window.
bool layout_range(const Layout *layout, unsigned first, uint32_t offset,
                  uint32_t length, uint32_t *flash);
bool layout_window(const Layout *layout, unsigned first, unsigned bank,
                   uint32_t offset, uint32_t length, uint32_t *flash);
