#pragma once
#include "device45.h"
#include "batch.h"

enum { SAVE_META=0x52000, SAVE_DATA=SAVE_META+LAYOUT_SECTOR,
       SAVE_END=SAVE_DATA+UNIT_BYTES };
_Static_assert(SAVE_END==0x5b000 && SAVE_END<=0x60000 && SAVE_META%LAYOUT_SECTOR==0,
               "keep prior test slots and traces intact");

typedef struct {
    const uint8_t *flash;
    ConfigIO config;
    // NULL data requests erase only. All non-NULL sources are in SRAM.
    bool (*replace)(uint32_t offset,const uint8_t *data,unsigned size);
    unsigned bank;
    uint32_t offset;
} Console45;

bool console_clean(const uint8_t *flash);
bool console_open(Console45 *c,uint8_t *image);
bool console_save(Console45 *c,const uint8_t *snapshot);
void console_run(ConfigIO io);
// USB boot only. Core 1 stays parked for the lifetime of this boot.
void console_usb_buffers(uint8_t *images[2]);
