cmake_minimum_required(VERSION 3.13)

set(CMAKE_C_STANDARD 11)

set(PICO_PLATFORM rp2040)
set(PICO_BOARD pico CACHE STRING "Original Pico")

include(pico_sdk_import.cmake)

option(CPAK_UNIFIED "Phase 4.6 unified read-only MSC and HID" OFF)
option(CPAK_BATCH "Experimental maintenance HID" OFF)
option(CPAK_V02 "Build the 45-pack standalone development firmware" OFF)
option(CPAK_PROVISION "Build only the v0.2 first-provisioning utility" OFF)
if(CPAK_UNIFIED)
    if(NOT CPAK_V02 OR CPAK_PROVISION)
        message(FATAL_ERROR "Unified USB requires the v0.2 standalone target")
    endif()
    set(CPAK_BATCH ON)
endif()
if(CPAK_PROVISION AND NOT CPAK_V02)
    message(FATAL_ERROR "Provisioning requires CPAK_V02")
endif()
if(CPAK_PROVISION)
    set(PROJECT CPAK2040-v02-PROVISION-45)
elseif(CPAK_UNIFIED)
    set(PROJECT CPAK2040-v02-45-phase4.6-dev)
elseif(CPAK_V02)
    set(PROJECT CPAK2040-v02-45-standalone-dev)
else()
    set(PROJECT CPAK2040-40-standalone-dev)
endif()

project(${PROJECT})

if(CPAK_V02)
    # Boot2 is assembled by the SDK, separately from the application.
    # 250 MHz clk_sys / 4 = 62.5 MHz QSPI, including first provisioning.
    add_compile_definitions(PICO_FLASH_SPI_CLKDIV=4)
    if(CPAK_PROVISION OR CPAK_UNIFIED)
        # Pin the firmware build stamp so the wizard can verify exact images.
        add_compile_definitions(PICO_PROGRAM_BUILD_DATE="Dec 25 2026")
    endif()
endif()
pico_sdk_init()

add_compile_options( -Ofast -Wall )

if(NOT PICO_BOARD STREQUAL "pico")
    message(FATAL_ERROR "Only the original pico is supported")
endif()
add_executable(${PROJECT})
if(CPAK_UNIFIED)
    target_compile_definitions(${PROJECT} PRIVATE CPAK_UNIFIED)
endif()
if(CPAK_V02)
    set(RESERVED_OFFSET 0x95000)
    if(CPAK_BATCH AND NOT CPAK_PROVISION)
        set(RESERVED_OFFSET 0x8b000)
        target_compile_definitions(${PROJECT} PRIVATE CPAK_BATCH)
        target_sources(${PROJECT} PRIVATE batch.c batch_usb.c)
        target_link_libraries(${PROJECT} pico_rand)
    endif()
    target_compile_definitions(${PROJECT} PRIVATE CPAK_V02 RESERVED_OFFSET=${RESERVED_OFFSET})
    target_sources(${PROJECT} PRIVATE layout.c config.c device45.c board45.c)
    if(CPAK_PROVISION)
        target_compile_definitions(${PROJECT} PRIVATE CPAK_PROVISION)
    else()
        target_sources(${PROJECT} PRIVATE navigation.c)
        target_link_libraries(${PROJECT} pico_unique_id)
    endif()
else()
    set(RESERVED_OFFSET 0xbf000)
    target_sources(${PROJECT} PRIVATE session.c)
endif()
pico_set_binary_type(${PROJECT} copy_to_ram)

pico_enable_stdio_usb(${PROJECT} 0)
pico_enable_stdio_uart(${PROJECT} 1)

pico_add_extra_outputs(${PROJECT})

if(NOT CPAK_PROVISION)
    target_sources(${PROJECT} PRIVATE main.c pak.c volume.c usb_descriptors.c msc_disk.c)
    target_link_libraries(${PROJECT} tinyusb_device tinyusb_board)
endif()

# Make sure TinyUSB can find tusb_config.h
target_include_directories(${PROJECT} PUBLIC
                           ${CMAKE_CURRENT_LIST_DIR})

target_link_libraries(${PROJECT} pico_stdlib pico_multicore hardware_flash)

find_package(Python3 REQUIRED COMPONENTS Interpreter)
set_property(TARGET ${PROJECT} APPEND PROPERTY LINK_DEPENDS
             ${CMAKE_CURRENT_SOURCE_DIR}/check_image.py)
add_custom_command(TARGET ${PROJECT} POST_BUILD
    COMMAND ${Python3_EXECUTABLE} ${CMAKE_CURRENT_SOURCE_DIR}/check_image.py
            $<TARGET_FILE:${PROJECT}> ${CMAKE_CURRENT_BINARY_DIR}/${PROJECT}.uf2 ${RESERVED_OFFSET} $<$<BOOL:${CPAK_V02}>:--div4>
    COMMAND_EXPAND_LISTS
    VERBATIM)
