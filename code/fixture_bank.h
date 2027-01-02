#pragma once
#include "sram_bench.h"

enum { FIXTURE_BANK_BYTES = 32, FIXTURE_BANK_GAP_US = 100,
       FIXTURE_BANK_0 = 0x5a, FIXTURE_BANK_1 = 0xa5 };

typedef struct {
    unsigned next, value;
    uint32_t last_us;
} FixtureBankCommand;

static inline bool fixture_upper_write(uint32_t older, uint32_t last, uint32_t pins) {
    return (last & CONTROL) == (PROBE_SELECT | PROBE_OE) &&
           (pins & CONTROL) == CONTROL &&
           !((older ^ last) & PROBE_BUS) && !((pins ^ last) & PROBE_ADDR);
}

static inline bool fixture_bank_byte_limit(FixtureBankCommand *command, unsigned address,
                                           unsigned value, uint32_t now, unsigned span, unsigned *bank) {
    if (!address) {
        command->next = value < span ? 1 : 0;
        command->value = value;
    } else if (!command->next || address != command->next || value != command->value ||
               now - command->last_us > FIXTURE_BANK_GAP_US) {
        command->next = 0;
    } else if (++command->next == FIXTURE_BANK_BYTES) {
        command->next = 0;
        *bank = command->value;
        return true;
    }
    command->last_us = now;
    return false;
}

static inline bool fixture_bank_byte(FixtureBankCommand *command, unsigned address,
                                     unsigned value, uint32_t now, unsigned *bank) {
    return fixture_bank_byte_limit(command,address,value,now,2,bank);
}
