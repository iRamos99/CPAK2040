#pragma once
#include "navigation.h"

// Phase 6 host model. Requests use decoded 32-byte block addresses.
enum { GAME_BLOCK_BYTES = 32, GAME_SELECT_BLOCK = UNIT_BYTES / GAME_BLOCK_BYTES };

typedef struct {
    // Drive selection through game_window_poll so a completed Pak change
    // resets the game window. Navigation still owns logical selection.
    Navigation navigation;
    unsigned internal_bank;
    bool ready;
} GameWindow;

bool game_window_start(GameWindow *game, NavigationIO io, uint8_t *active,
                       uint8_t *spare, size_t capacity, uint32_t now);
Action game_window_poll(GameWindow *game, bool raw, uint32_t now);
bool game_window_read(const GameWindow *game, unsigned block, uint8_t *data);
bool game_window_write(GameWindow *game, unsigned block, const uint8_t *data, uint32_t now);
