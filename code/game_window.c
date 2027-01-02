#include "game_window.h"

bool game_window_start(GameWindow *game, NavigationIO io, uint8_t *active,
                       uint8_t *spare, size_t capacity, uint32_t now) {
    game->internal_bank = 0;
    game->ready = nav_start(&game->navigation, io, 2, active, spare, capacity, now);
    return game->ready;
}

Action game_window_poll(GameWindow *game, bool raw, uint32_t now) {
    if (!game->ready) return NONE;
    unsigned previous = game->navigation.choice.bank;
    Action action = nav_poll(&game->navigation, raw, now);
    if (game->navigation.choice.bank != previous) game->internal_bank = 0;
    return action;
}

static bool window_available(const GameWindow *game) {
    const Navigation *nav = &game->navigation;
    return game->ready && nav->status != RECOVERY && !nav->fault && !nav->usb;
}

bool game_window_read(const GameWindow *game, unsigned block, uint8_t *data) {
    if (!data || !window_available(game) || block >= GAME_SELECT_BLOCK) return false;
    const Navigation *nav = &game->navigation;
    uint32_t address;
    if (!layout_window(&nav->config.layout, nav->choice.bank, game->internal_bank,
                       block * GAME_BLOCK_BYTES, GAME_BLOCK_BYTES, &address)) return false;
    uint32_t active_base = UNIT_BASE + nav->choice.bank * UNIT_BYTES;
    memcpy(data, nav->active + (address - active_base), GAME_BLOCK_BYTES);
    return true;
}

bool game_window_write(GameWindow *game, unsigned block, const uint8_t *data, uint32_t now) {
    if (!data || !window_available(game) || block > GAME_SELECT_BLOCK) return false;
    Navigation *nav = &game->navigation;
    uint32_t address;
    if (block == GAME_SELECT_BLOCK) {
        // The library repeats the requested bank across the payload.
        unsigned requested = data[0];
        for (unsigned i = 1; i < GAME_BLOCK_BYTES; ++i)
            if (data[i] != requested) return false;
        if (!layout_window(&nav->config.layout, nav->choice.bank, requested,
                           0, GAME_BLOCK_BYTES, &address)) return false;
        game->internal_bank = requested;
        return true;
    }

    uint32_t offset = block * GAME_BLOCK_BYTES;
    if (!layout_window(&nav->config.layout, nav->choice.bank, game->internal_bank,
                       offset, GAME_BLOCK_BYTES, &address)) return false;
    // Work on a fixed copy and validate the entire block before writing.
    uint8_t bytes[GAME_BLOCK_BYTES];
    memcpy(bytes, data, sizeof bytes);
    for (unsigned i = 0; i < sizeof bytes; ++i)
        if (!nav_write(nav, game->internal_bank, offset + i, bytes[i], now)) return false;
    return true;
}
