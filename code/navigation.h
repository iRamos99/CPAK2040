#pragma once
#include "config.h"
#include "pak.h"

// Serialized host model only. The owner supplies two independent buffers,
// each large enough for the configured maximum. No GPIO or flash driver.
typedef struct {
    ConfigIO config;
    bool (*load)(uint32_t offset, uint8_t *image, uint32_t size);
    bool (*store_verified)(uint32_t offset, const uint8_t *snapshot, uint32_t size);
} NavigationIO;

typedef struct {
    NavigationIO io;
    Configuration config;
    ConfigStatus status;
    Selection choice;
    Led led;
    Button button;
    uint8_t *active, *spare;
    Action queue[8], usb;
    unsigned pending;
    uint32_t last_write;
    bool dirty, busy, overflow, fault;
} Navigation;

bool nav_start(Navigation *n, NavigationIO io, unsigned max_span,
               uint8_t *active, uint8_t *spare, size_t capacity, uint32_t now);
bool nav_write(Navigation *n, unsigned bank, uint32_t offset, uint8_t value, uint32_t now);
bool nav_request(Navigation *n, Action action);
bool nav_target(const Layout *layout,unsigned first,Action action,PackSpan *pack);
Action nav_poll(Navigation *n, bool raw, uint32_t now);
bool nav_light(const Navigation *n, uint32_t now);
