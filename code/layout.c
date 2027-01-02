#include "layout.h"

bool layout_valid(const Layout *layout) {
    if (!layout || !layout->max_span || layout->max_span > MODEL_MAX_SPAN) return false;
    for (unsigned f = 0; f < LAYOUT_FOLDERS; ++f) {
        unsigned mask = layout->starts[f], span = 0;
        if (!(mask & 1u)) return false;
        for (unsigned i = 0; i < CONFIG_UNITS; ++i) {
            if (mask & (1u << i)) span = 0;
            if (++span > layout->max_span) return false;
        }
    }
    return true;
}

// Resolve a logical pack or a folder-relative physical unit. Validate the
// whole layout before returning any mapping, even for the implicit P09.
static bool resolve(const Layout *layout, unsigned folder, unsigned index,
                    bool physical, PackSpan *out) {
    if (!out || folder >= LAYOUT_FOLDERS || index >= FOLDER_UNITS ||
        !layout_valid(layout)) return false;
    unsigned base = folder * FOLDER_UNITS;
    if (index == COMPAT_PACK) {
        *out = (PackSpan){folder, COMPAT_PACK, base + CONFIG_UNITS, 1};
        return true;
    }
    unsigned mask = layout->starts[folder];
    for (unsigned start = 0, pack = 0; start < CONFIG_UNITS; ++pack) {
        unsigned end = start + 1;
        while (end < CONFIG_UNITS && !(mask & (1u << end))) ++end;
        if (physical ? index < end : index == pack) {
            *out = (PackSpan){folder, pack, base + start, end - start};
            return true;
        }
        start = end;
    }
    return false;
}

bool layout_pack(const Layout *layout, unsigned folder, unsigned pack, PackSpan *out) {
    return resolve(layout, folder, pack, false, out);
}

bool layout_owner(const Layout *layout, unsigned unit, PackSpan *out) {
    return unit < TOTAL_UNITS &&
           resolve(layout, unit / FOLDER_UNITS, unit % FOLDER_UNITS, true, out);
}

bool layout_selection(const Layout *layout, unsigned first, PackSpan *out) {
    PackSpan owner;
    if (!out || !layout_owner(layout, first, &owner) || owner.first != first) return false;
    *out = owner;
    return true;
}

static bool checked_range(unsigned unit, uint32_t size, uint32_t offset,
                          uint32_t length, uint32_t *flash) {
    if (!flash || !length || offset >= size || length > size - offset) return false;
    *flash = UNIT_BASE + unit * UNIT_BYTES + offset;
    return true;
}

bool layout_range(const Layout *layout, unsigned first, uint32_t offset,
                  uint32_t length, uint32_t *flash) {
    PackSpan pack;
    return layout_selection(layout, first, &pack) &&
           checked_range(first, pack.span * UNIT_BYTES, offset, length, flash);
}

bool layout_window(const Layout *layout, unsigned first, unsigned bank,
                   uint32_t offset, uint32_t length, uint32_t *flash) {
    PackSpan pack;
    return layout_selection(layout, first, &pack) && bank < pack.span &&
           checked_range(first + bank, UNIT_BYTES, offset, length, flash);
}
