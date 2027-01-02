#pragma once
#include "device45.h"
#include "batch.h"

enum { SAVE_META=0x52000, SAVE_DATA=SAVE_META+LAYOUT_SECTOR,
       SAVE_END=SAVE_DATA+UNIT_BYTES };
_Static_assert(SAVE_END==0x5b000 && SAVE_END<=0x60000 && SAVE_META%LAYOUT_SECTOR==0,
               "keep prior test slots and traces intact");
#ifdef CPAK_CONSOLE_LAYOUT
enum { CONSOLE_MAX_SPAN=USB_MAX_SPAN, SAVE_EXTRA_1=0x10000, SAVE_EXTRA_2=0x81000 };
_Static_assert(SAVE_EXTRA_1+UNIT_BYTES<=0x1e000 && SAVE_EXTRA_2>=0x81000 &&
               SAVE_EXTRA_2+UNIT_BYTES<=SCRATCH && !(SAVE_EXTRA_1%LAYOUT_SECTOR) &&
               !(SAVE_EXTRA_2%LAYOUT_SECTOR),"expanded save journal reservations");
static inline unsigned console_journal_offset(unsigned bank) {
    return bank==0 ? SAVE_DATA : bank==1 ? SAVE_EXTRA_1 : SAVE_EXTRA_2;
}
#else
enum { CONSOLE_MAX_SPAN=1 };
#endif

typedef struct {
    const uint8_t *flash;
    ConfigIO config;
    // NULL data requests erase only. All non-NULL sources are in SRAM.
    bool (*replace)(uint32_t offset,const uint8_t *data,unsigned size);
    unsigned bank;
    uint32_t offset;
#ifdef CPAK_CONSOLE_LAYOUT
    unsigned span;
    uint32_t generation;
#endif
} Console45;

bool console_clean(const uint8_t *flash);
bool console_open(Console45 *c,uint8_t *image);
bool console_save(Console45 *c,const uint8_t *snapshot);
void console_run(ConfigIO io);
// USB boot only. Core 1 stays parked for the lifetime of this boot.
void console_usb_buffers(uint8_t *images[2]);
