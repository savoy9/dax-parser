# Native AOT & Python FFI Sample

This sample compiles `Semanticus.Dax` into a native shared library (`.so` on Linux, `.dylib` on macOS, `.dll` on Windows) using .NET 10 Native AOT (`NativeLib=Shared`), then calls it directly from Python with `ctypes` and zero .NET runtime required at call time.

## Build and run (Linux x64)

Requires .NET 10 SDK plus a C/C++ toolchain (`clang` + `zlib` dev headers on Linux).

```bash
dotnet publish samples/NativeAotFfi/NativeAotFfi.csproj \
  -c Release -r linux-x64 -warnaserror -o dist/native-ffi

python3 samples/NativeAotFfi/example.py dist/native-ffi/SemanticusDaxFfi.so
```

For macOS ARM64 use `-r osx-arm64` (`.dylib`); for Windows x64 use `-r win-x64` (`.dll`).
