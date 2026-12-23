#include "device45.h"

bool provision_standard(ConfigIO io) {
    const Configuration initial = {{{0xff,0xff,0xff,0xff,0xff},1},STANDARD_GENERATION};
    // Preflight the entire reservation before any erase. The page reader
    // needs only page-sized access, including for the tails of the sectors.
    if (!io.read) return false;
    for (uint32_t address = LAYOUT_BASE; address < UNIT_BASE; address += CONFIG_PAGE) {
        if (address < SELECTION_BASE && address % LAYOUT_SECTOR == 0) continue;
        const uint8_t *p = io.read(address);
        if (!p) return false;
        for (unsigned i = 0; i < CONFIG_PAGE; ++i)
            if (p[i] != 0xff) return false;
    }
    return config_provision(io, &initial);
}

bool restore_destination(const Navigation *nav, const Volume *v, unsigned bank,
                         const uint8_t *image, uint32_t *offset) {
    return nav->status != RECOVERY && !nav->fault && !nav->overflow &&
           !nav->dirty && !nav->busy && nav->usb == RESTORE &&
           bank == nav->choice.bank && bank == nav->choice.saved &&
           bank == v->target && image == v->image && v->covered == UNIT_BYTES &&
           v->writable && !v->failed && !v->committed && !v->ejected &&
           nav->config.generation == STANDARD_GENERATION &&
           nav->config.layout.max_span == 1 &&
           config_current(nav->io.config, &nav->config) &&
           layout_range(&nav->config.layout, bank, 0, UNIT_BYTES, offset);
}
