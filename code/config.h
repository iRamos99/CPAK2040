#pragma once
#include "layout.h"

enum { CONFIG_PAGE = 256 };

typedef struct {
    Layout layout;
    uint32_t generation;
} Configuration;

// Backend returns a readable page, or NULL on I/O failure. Replacement
// erases one metadata sector and programs its first page.
typedef struct {
    const uint8_t *(*read)(uint32_t offset);
    bool (*replace)(uint32_t offset, const uint8_t *page);
} ConfigIO;

typedef enum { RECOVERY, DEGRADED, MIRRORED } ConfigStatus;

ConfigStatus config_load(ConfigIO io, unsigned max_span, Configuration *out);
// Offline maintenance only. No live layout changes or pack conversion.
bool config_provision(ConfigIO io, const Configuration *approved);
bool config_current(ConfigIO io, const Configuration *active);
bool selection_load(ConfigIO io, const Configuration *active, unsigned *first);
bool selection_verified(ConfigIO io, const Configuration *active, unsigned *first);
bool selection_save(ConfigIO io, const Configuration *active, unsigned first);
#ifdef CPAK_USB_LAYOUT
enum { USB_MAX_SPAN = 3 };
// Used by the guarded batch to compare the source and publish the target.
void config_encode_page(uint8_t *page, const Configuration *c, unsigned first);
#endif
