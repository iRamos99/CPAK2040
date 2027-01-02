#include "pico/stdlib.h"
#include "hardware/flash.h"
#include "hardware/sync.h"
#include "hardware/structs/ioqspi.h"
#include "hardware/structs/sio.h"
#include "pico/time.h"
#include "hardware/watchdog.h"

// USB-related
#include "bsp/board.h"
#include "tusb_config.h"

// Shared USB and BOOTSEL helpers. The legacy standalone entry point
// keeps core 1 parked. For current console startup see board45.c.
// See docs2/upstream-bus.c.txt for the original GPIO loop and pin map.
#include "volume.h"
#include "tusb.h"
#ifdef CPAK_V02
#include "pico/unique_id.h"
#ifdef CPAK_UNIFIED
#include "batch.h"
#include "hardware/structs/watchdog.h"
#endif
char usb_serial[22]="CPAK";
#endif

#define LED_INT 25
#define FLASH_CS_PIN 1
#ifdef CPAK_CONSOLE_LAYOUT
#include "console_memory.h"
#define usb console_memory.usb.volume
#else
static Volume usb;
#endif


// BOOTSEL shares flash CS. Run entirely from SRAM with interrupts masked.
uint32_t __no_inline_not_in_flash_func( getBootSelButton() ) {
  // Not interrupt-safe.
  uint32_t ints = save_and_disable_interrupts();

  // High-Z to Flash CS
  hw_write_masked( &ioqspi_hw->io[ FLASH_CS_PIN ].ctrl,
    GPIO_OVERRIDE_LOW << IO_QSPI_GPIO_QSPI_SS_CTRL_OEOVER_LSB,
    IO_QSPI_GPIO_QSPI_SS_CTRL_OEOVER_BITS );

  // Sleep function is in Flash (which is not working now), so we just
  // count up a bit.
  for ( volatile int32_t i = 0; i < 3000; ++i );

  // Read out the button state.
  uint32_t b = !( sio_hw->gpio_hi_in & ( 1u << FLASH_CS_PIN ) );

  // Enable the CS pin again.
  hw_write_masked( &ioqspi_hw->io[ FLASH_CS_PIN ].ctrl,
    GPIO_OVERRIDE_NORMAL << IO_QSPI_GPIO_QSPI_SS_CTRL_OEOVER_LSB,
    IO_QSPI_GPIO_QSPI_SS_CTRL_OEOVER_BITS );

  // Restore interrupts.
  restore_interrupts ( ints );

  return b;
}


uint32_t millis_now(void) {
    return (uint32_t)to_ms_since_boot(get_absolute_time());
}

Volume *usb_volume(void) {
    return &usb;
}

void tud_mount_cb(void) {
    volume_reconfigured(&usb);
#ifdef CPAK_BATCH
    extern void batch_mount(Volume *);
    batch_mount(&usb);
#endif
}

void tud_umount_cb(void) {
    usb.ejected = true;
#ifdef CPAK_BATCH
    extern void batch_disconnect(void);
    batch_disconnect();
#endif
}

void enter_usb(Action mode, unsigned target) {
#ifdef CPAK_V02
    pico_unique_board_id_t id;
    pico_get_unique_board_id(&id);
    pico_get_unique_board_id_string(usb_serial+4,17);
    // Separate volume geometry from the legacy backup/restore disk cache.
#ifdef CPAK_UNIFIED
    if(mode!=MAINTENANCE) return;
    usb_serial[20]='U';
    if(!mount_maintenance(&usb,target,id.id,(const uint8_t *)XIP_BASE)) return;
#else
    usb_serial[20]=mode==MAINTENANCE ? 'M' : 'P';
    if (mode==MAINTENANCE) {
        if (!mount_maintenance(&usb,target,id.id,(const uint8_t *)XIP_BASE)) return;
    } else
#endif
#endif
#ifndef CPAK_UNIFIED
    if (!mount_volume(&usb, mode == RESTORE, target)) return;
#endif
    gpio_put(LED_INT,false);
    board_init();
    tusb_init();
#ifndef CPAK_V02
    bool resetting = false;
    uint32_t done = 0;
#endif
    while (true) {
        tud_task();
#ifdef CPAK_UNIFIED
        if(batch_return_due(millis_now())) {
            tud_disconnect();
            watchdog_hw->scratch[0]=USB_RETURN_MAGIC;
            watchdog_reboot(0,0,600);
            while(true) tight_loop_contents();
        }
#endif
#ifdef CPAK_V02
        if (restore_reset_due(millis_now())) {
#else
        if (usb.committed && !resetting) {
            done = millis_now();
            resetting = true;
        }
        if (resetting && millis_now() - done >= 500) {
#endif
            watchdog_reboot(0,0,1);
            while (true) tight_loop_contents();
        }
    }
}
