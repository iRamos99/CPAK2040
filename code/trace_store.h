#pragma once
#include <stdbool.h>
#include <stdint.h>

enum {
    TRACE_BASE = 0x60000, TRACE_META = 0x80000, TRACE_PAGE = 256,
    TRACE_WORDS = 15 * 1024, TRACE_BYTES = TRACE_WORDS * 4,
    TRACE_BANK_DIV = 16, TRACE_BANK_CYCLES = 2 * TRACE_BANK_DIV,
    TRACE_TIMEOUT = 1, TRACE_STALL = 2, TRACE_DMA = 4, TRACE_SHORT = 8
};
typedef struct {
    uint8_t magic[8], board[8];
    uint32_t hz, cycles, words, status[2], crc[2];
    uint8_t reserved[208];
    uint32_t checksum;
} TraceHeader;
typedef struct {
    TraceHeader header;
    uint32_t samples[2][TRACE_WORDS];
} Trace;
_Static_assert(sizeof(TraceHeader)==TRACE_PAGE && sizeof(Trace)==TRACE_PAGE+2*TRACE_BYTES,
               "trace file layout");
_Static_assert(TRACE_BASE+2*TRACE_BYTES<=0x7f000 && TRACE_META+4096<=0x8b000,
               "keep factory sector and recovery area intact");

typedef bool (*TraceProgram)(uint32_t offset, const uint8_t *src, unsigned n);
bool trace_empty(const uint8_t *flash);
bool trace_prepare(Trace *t);
bool trace_range(uint32_t offset, unsigned n);
bool trace_save(const uint8_t *flash, Trace *t, const uint8_t id[8], TraceProgram program);
bool trace_load(const uint8_t *flash, Trace *t, const uint8_t id[8]);
void trace_mount(const Trace *trace, bool empty);
