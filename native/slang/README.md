# AlvorKit.Slang.Native

Native Shader Slang compiler runtime libraries (`slang-compiler` and `slang-glslang`) built
from upstream `https://github.com/shader-slang/slang` for `win-x64`, `win-arm64`,
`linux-x64`, `linux-arm64`, `osx-arm64`, and `osx-x64`.

Consumed by `AlvorKit.ShaderCompiler` and `AlvorKit.Script.ShaderCompile` so build-time
and opt-in runtime Slang compilation works without requiring a system Vulkan SDK install.
