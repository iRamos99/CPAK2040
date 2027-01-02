#pragma once
#include "layout.h"
#ifdef CPAK_USB_LAYOUT
#include "config.h"
bool batch_layout_state(const uint8_t *flash,Configuration *config,unsigned *selected);
#endif
#ifdef CPAK_UNIFIED
#define USB_RETURN_MAGIC 0x43505536u
bool batch_return_due(uint32_t now);
#endif

enum { LOG_A=LAYOUT_BASE-2*LAYOUT_SECTOR, LOG_B=LOG_A+LAYOUT_SECTOR,
       SCRATCH=LOG_A-UNIT_BYTES, PLAN_SIZE=256, FRAME=64 };
_Static_assert(SCRATCH==0x8b000 && SCRATCH%LAYOUT_SECTOR==0 &&
               LOG_B+LAYOUT_SECTOR==LAYOUT_BASE,"batch reservation");
typedef bool (*Replace)(unsigned offset,const uint8_t *ram,unsigned bytes);
typedef struct {
    const uint8_t *flash;
    uint8_t *stage;
    Replace replace;
    uint8_t board[8], plan[PLAN_SIZE];
    uint64_t session;
    unsigned selected, sequence, used, next;
    bool armed, offline;
} Batch;

uint32_t batch_crc(const uint8_t *p,unsigned n);
bool batch_pending(const uint8_t *flash);
bool batch_frame(Batch *b,const uint8_t *in,uint8_t *out);

