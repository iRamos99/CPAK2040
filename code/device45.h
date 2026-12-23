#pragma once
#include "navigation.h"
#include "volume.h"

// Only generation 1 with all 45 single-unit packs has a Phase 3 USB identity.
enum { STANDARD_GENERATION = 1 };
bool provision_standard(ConfigIO io);
bool restore_destination(const Navigation *nav, const Volume *v, unsigned bank,
                         const uint8_t *image, uint32_t *offset);
