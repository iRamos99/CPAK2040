#include <assert.h>
#include <stdio.h>
#include "bus_probe.h"

static unsigned pulses(ProbeLed *led, BusProbe *p, uint32_t base) {
    unsigned edges = 0;
    bool previous = false;
    for (unsigned us = 0; us < PROBE_FRAME_US; us += 10000) {
        bool high = probe_light(led, p, base + us);
        edges += high && !previous;
        previous = high;
    }
    return edges;
}

int main(void) {
    const uint32_t idle = PROBE_SELECT | PROBE_OE | PROBE_WE;
    assert(PROBE_BUS == 0x1c7fffffu);
    const unsigned codes[] = {4,1,4,1,3,1,2,1};
    for (unsigned c = 0; c < 8; ++c) {
        uint32_t pins = c << 26;
        BusProbe stuck = probe_start(pins);
        probe_sample(&stuck, pins);
        assert(probe_code(&stuck) == 1);
        BusProbe p = probe_start(idle);
        probe_sample(&p, pins);
        assert(probe_code(&p) <= 2);
        probe_sample(&p, pins | 0x7f8000u | (1u << 25));
        assert(probe_code(&p) == codes[c]);
        uint32_t start = UINT32_MAX - 123456;
        ProbeLed led = {start, 1, 200000};
        assert(pulses(&led, &p, start) == 1);
        assert(pulses(&led, &p, start + PROBE_FRAME_US) == codes[c]);
        assert(led.on_us == 400000);
    }
    BusProbe p = probe_start(idle);
    probe_sample(&p, PROBE_WE);
    probe_sample(&p, idle);
    assert(probe_code(&p) == 2);
    probe_sample(&p, PROBE_WE);
    probe_sample(&p, PROBE_WE | 1);
    ProbeLed led = {0, 1, 200000};
    assert(probe_light(&led, &p, 4000000));
    assert(led.count == 3 && led.on_us == 200000);
    probe_sample(&p, PROBE_OE);
    probe_sample(&p, PROBE_OE);
    assert(probe_code(&p) == 5);
    assert(!probe_light(&led, &p, 5800000) && led.count == 3);
    assert(pulses(&led, &p, 8000000) == 5);
    assert(pulses(&led, &p, 12000000) == 5);
    puts("PASS passive bus codes, strobe filtering, address activity, LED grouping and wrap");
}
