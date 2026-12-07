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

#ifdef __cplusplus
}
#endif