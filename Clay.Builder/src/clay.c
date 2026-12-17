#define CLAY_IMPLEMENTATION
#include "clay/clay.h"

#ifdef __cplusplus
extern "C" {
#endif

CLAY_DLL_EXPORT bool Clay_HasActiveTransitions(void) {
    Clay_Context* context = Clay_GetCurrentContext();
    if (!context) {
        return false;
    }
    for (int32_t i = 0; i < context->transitionDatas.length; i++) {
        Clay__TransitionDataInternal* data = Clay__TransitionDataInternalArray_Get(&context->transitionDatas, i);
        if (data && data->state != CLAY_TRANSITION_STATE_IDLE) {
            return true;
        }
    }
    return false;
}

CLAY_DLL_EXPORT void Clay_ClearScrollContainers(void) {
    Clay_Context* context = Clay_GetCurrentContext();
    if (!context) {
        return;
    }
    context->scrollContainerDatas.length = 0;
}

// Clay sizes its clip/scroll container table at a fixed 100 entries. Every element with a clip uses one entry
// per frame, so long lists of clipped elements hit CLAY_ERROR_TYPE_INTERNAL_ERROR. These two functions let the
// host size the table instead (for example to the element limit), without changing clay.h.

static uint32_t Clay__ClipContainerBytes(int32_t count) {
    // One array, plus worst-case alignment padding.
    return (uint32_t)count * (uint32_t)sizeof(Clay__ScrollContainerDataInternal) + 64;
}

// Arena size needed for Clay_Initialize followed by Clay_SetMaxClipContainerCount(count).
// Uses the current context's element limits, like Clay_MinMemorySize.
CLAY_DLL_EXPORT uint32_t Clay_MinMemorySizeWithClipContainers(int32_t count) {
    return Clay_MinMemorySize() + (count > 0 ? Clay__ClipContainerBytes(count) : 0);
}

// Replaces the clip/scroll container table with one of `count` entries, keeping existing entries (scroll
// positions) that fit. Call between layouts, after Clay_Initialize. The arena must have room: size it with
// Clay_MinMemorySizeWithClipContainers. Returns false, changing nothing, when there is no room or no context.
CLAY_DLL_EXPORT bool Clay_SetMaxClipContainerCount(int32_t count) {
    Clay_Context* context = Clay_GetCurrentContext();
    if (!context || count <= 0) {
        return false;
    }

    Clay_Arena* arena = &context->internalArena;

    // Ephemeral memory is rebuilt at every layout; measure its size, then move it past the new table.
    Clay__InitializeEphemeralMemory(context);
    uintptr_t ephemeralSize = arena->nextAllocation - context->arenaResetOffset;
    if (context->arenaResetOffset + Clay__ClipContainerBytes(count) + ephemeralSize > arena->capacity) {
        return false;
    }

    Clay__ScrollContainerDataInternalArray old = context->scrollContainerDatas;
    arena->nextAllocation = context->arenaResetOffset;
    Clay__ScrollContainerDataInternalArray table = Clay__ScrollContainerDataInternalArray_Allocate_Arena(count, arena);
    int32_t keep = old.length < count ? old.length : count;
    for (int32_t i = 0; i < keep; i++) {
        table.internalArray[i] = old.internalArray[i];
    }
    table.length = keep;

    context->scrollContainerDatas = table;
    context->arenaResetOffset = arena->nextAllocation;
    Clay__InitializeEphemeralMemory(context);
    return true;
}

// Capacity of the clip/scroll container table (100 unless changed by Clay_SetMaxClipContainerCount).
CLAY_DLL_EXPORT int32_t Clay_GetMaxClipContainerCount(void) {
    Clay_Context* context = Clay_GetCurrentContext();
    return context ? context->scrollContainerDatas.capacity : 0;
}

#ifdef __cplusplus
}
#endif