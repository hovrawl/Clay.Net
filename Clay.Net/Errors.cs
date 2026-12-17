// Ported from Clay (https://github.com/nicbarker/clay), (c) 2024 Nic Barker, zlib licence.
// This is an altered C# version of clay.h, not the original. See PORTING.md for the source map.

namespace Clay.Net;

// clay.h: Clay_ErrorType. Capacity errors from upstream are kept for parity of the enum but the
// port never raises them (no arena, no fixed caps). See PORTING.md D1.
public enum ErrorType : byte
{
    TextMeasurementFunctionNotProvided,
    ArenaCapacityExceeded,
    ElementsCapacityExceeded,
    TextMeasurementCapacityExceeded,
    DuplicateId,
    FloatingContainerParentNotFound,
    PercentageOver1,
    InternalError,
    UnbalancedOpenClose,
    HashMapCapacityExceeded,
}

// clay.h: Clay_ErrorData
public readonly record struct ErrorData(ErrorType ErrorType, string ErrorText, object? UserData);

// clay.h: Clay_ErrorHandler
public delegate void ErrorHandler(ErrorData error);
