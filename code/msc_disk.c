/*
 * The MIT License (MIT)
 *
 * Copyright (c) 2019 Ha Thach (tinyusb.org)
 *
 * Permission is hereby granted, free of charge, to any person obtaining a copy
 * of this software and associated documentation files (the "Software"), to deal
 * in the Software without restriction, including without limitation the rights
 * to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
 * copies of the Software, and to permit persons to whom the Software is
 * furnished to do so, subject to the following conditions:
 *
 * The above copyright notice and this permission notice shall be included in
 * all copies or substantial portions of the Software.
 *
 * THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
 * IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
 * FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
 * AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
 * LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
 * OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
 * THE SOFTWARE.
 *
 */
#include "tusb.h"
#include "volume.h"

extern Volume *usb_volume(void);

// Invoked when received SCSI_CMD_INQUIRY
// Application fill vendor id, product id and revision with string up to 8, 16, 4 characters respectively
void tud_msc_inquiry_cb(uint8_t lun, uint8_t vendor_id[8], uint8_t product_id[16], uint8_t product_rev[4])
{
  (void)lun;

  const char vid[] = "TinyUSB";
  const char pid[] = "Mass Storage";
  const char rev[] = "1.0";

  memcpy(vendor_id, vid, strlen(vid));
  memcpy(product_id, pid, strlen(pid));
  memcpy(product_rev, rev, strlen(rev));
}


bool tud_msc_test_unit_ready_cb(uint8_t lun) {
    // A failed restore still has readable media.
    if (!lun && !usb_volume()->ejected) return true;
    tud_msc_set_sense(lun,SCSI_SENSE_NOT_READY,0x3a,0);
    return false;
}

void tud_msc_capacity_cb(uint8_t lun, uint32_t *count, uint16_t *size) {
    *count = lun ? 0 : capacity(usb_volume());
    *size = BLOCK;
}

bool tud_msc_start_stop_cb(uint8_t lun, uint8_t power, bool start, bool eject) {
    (void)power;
    if (lun) return false;
    if (eject && !start) usb_volume()->ejected = true;
    return !start || !usb_volume()->ejected;
}

#ifdef CPAK_V02
extern uint32_t millis_now(void);
static bool status_sent, reading;
static uint32_t last_status;

#ifdef CPAK_UNIFIED
bool msc_read_active(void) { return reading; }
#endif
bool restore_reset_due(uint32_t now) {
    return usb_volume()->committed && status_sent && !reading && now - last_status >= 500;
}

// TinyUSB calls this after the host receives the command status wrapper.
void tud_msc_write10_complete_cb(uint8_t lun) {
    if (!lun && usb_volume()->committed) {
        last_status = millis_now();
        status_sent = true;
    }
}

void tud_msc_read10_complete_cb(uint8_t lun) {
    // Reads must finish, but polling must not postpone reset indefinitely.
    if (!lun) reading = false;
}

bool tud_msc_is_writable_cb(uint8_t lun) {
    Volume *v = usb_volume();
    // TinyUSB gates the entire WRITE10 here. disk_write checks each LBA.
    return !lun && v->writable && !v->ejected && !v->failed;
}
#else
// TinyUSB checks writability again before every sector of one WRITE10.
static bool finishing_directory;

bool tud_msc_is_writable_cb(uint8_t lun) {
    Volume *v = usb_volume();
    return !lun && v->writable && !v->ejected && !v->failed &&
           (!v->committed || finishing_directory);
}

void tud_msc_write10_complete_cb(uint8_t lun) {
    (void)lun;
    finishing_directory = false;
}

#endif

int32_t tud_msc_read10_cb(uint8_t lun, uint32_t lba, uint32_t offset, void *buf, uint32_t n) {
#ifdef CPAK_V02
    if (!lun && !usb_volume()->ejected) reading = true;
#endif
    if (!lun && disk_read(usb_volume(),lba,offset,buf,n)) return (int32_t)n;
    tud_msc_set_sense(lun,SCSI_SENSE_ILLEGAL_REQUEST,0x21,0);
    return -1;
}

int32_t tud_msc_write10_cb(uint8_t lun, uint32_t lba, uint32_t offset, uint8_t *buf, uint32_t n) {
#ifdef CPAK_V02
    if (!lun) status_sent = false;
#endif
    if (!lun && disk_write(usb_volume(),lba,offset,buf,n)) {
#ifndef CPAK_V02
        finishing_directory = usb_volume()->committed;
#endif
        return (int32_t)n;
    }
    tud_msc_set_sense(lun,SCSI_SENSE_DATA_PROTECT,0x27,0);
    return -1;
}

int32_t tud_msc_scsi_cb(uint8_t lun, const uint8_t cmd[16], void *buf, uint16_t n) {
    (void)buf;
    (void)n;
    if (!lun && cmd[0] == SCSI_CMD_PREVENT_ALLOW_MEDIUM_REMOVAL) return 0;
    tud_msc_set_sense(lun,SCSI_SENSE_ILLEGAL_REQUEST,0x20,0);
    return -1;
}
