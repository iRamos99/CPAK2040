// Phase 5A.1: no controller outputs, flash operations, UART or USB tasks.
#include "pico/stdlib.h"
#include "bus_probe.h"

enum { LED_PIN = 25 };
_Static_assert(!(PROBE_BUS & (1u << LED_PIN)), "LED overlaps controller bus");

int main(void) {
    set_sys_clock_khz(250000, true);
    for (unsigned pin = 0; pin <= 28; ++pin) {
        if (!(PROBE_BUS & (1u << pin))) continue;
        gpio_init(pin); // SIO input
        gpio_disable_pulls(pin);
    }
    gpio_init(LED_PIN);
    gpio_set_dir(LED_PIN, GPIO_OUT);
    BusProbe probe = probe_start(gpio_get_all());
    ProbeLed led = {time_us_32(), 1, 200000};
    while (true) {
        // Amortize LED/timer work without sleeping during playback.
        for (unsigned i = 0; i < 256; ++i)
            probe_sample(&probe, gpio_get_all());
        gpio_put(LED_PIN, probe_light(&led, &probe, time_us_32()));
    }
}
