#pragma once
#include "session5c.h"
#include "volume.h"

// One power source and mode for each boot. USB mode never launches core 1.
typedef union {
    LivePak console[2];
    struct {
        Volume volume;
        uint8_t stage[UNIT_BYTES];
    } usb;
} ConsoleMemory;

_Static_assert(sizeof(ConsoleMemory)==2*sizeof(LivePak),"USB buffers must fit in the console allocation");
extern ConsoleMemory console_memory;
