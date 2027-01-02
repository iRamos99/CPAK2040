#include "fixture_bank.h"
#include <assert.h>
#include <stdio.h>

static void burst(FixtureBankCommand *command, unsigned count, unsigned value,
                  uint32_t gap, uint32_t *now, unsigned *bank, bool accepted) {
    for (unsigned i=0; i<count; ++i) {
        assert(fixture_bank_byte(command,i,value,*now,bank)==(accepted && i==count-1));
        *now+=gap;
    }
}

int main(void) {
    FixtureBankCommand command={0};
    unsigned bank=0;
    uint32_t now=UINT32_MAX-100;
    burst(&command,32,1,33,&now,&bank,true);
    assert(bank==1);
    burst(&command,31,0,33,&now,&bank,false);
    assert(bank==1);
    burst(&command,32,0xfe,33,&now,&bank,false);
    burst(&command,32,2,33,&now,&bank,false);
    burst(&command,32,0,FIXTURE_BANK_GAP_US+1,&now,&bank,false);
    assert(!fixture_bank_byte(&command,0,0,now,&bank));
    assert(!fixture_bank_byte(&command,1,1,now+33,&bank) && !command.next);
    assert(!fixture_bank_byte(&command,0,0,now+66,&bank));
    assert(!fixture_bank_byte(&command,2,0,now+99,&bank) && !command.next);
    assert(bank==1);
    burst(&command,32,0,33,&now,&bank,true);
    assert(bank==0);

    const uint32_t upper=PROBE_SELECT|PROBE_OE|(1u<<15)|8u;
    assert(fixture_upper_write(upper,upper,upper|PROBE_WE));
    assert(!fixture_upper_write(upper^1u,upper,upper|PROBE_WE));
    assert(!fixture_upper_write(upper,upper,(upper|PROBE_WE)^1u));
    assert(!fixture_upper_write(upper^PROBE_SELECT,upper^PROBE_SELECT,upper|PROBE_WE));
    assert(!fixture_upper_write(upper^PROBE_OE,upper^PROBE_OE,(upper^PROBE_OE)|PROBE_WE));
    puts("PASS fixture bank-zero and bank-one bursts, malformed requests, gap and timer wrap");
}
