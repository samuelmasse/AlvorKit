# AlvorKit.OpenGL

OpenGL bindings generated from the Khronos [OpenGL registry](https://github.com/KhronosGroup/OpenGL-Registry) (gl.xml): the 4.6 core profile command surface with typed enum groups.

Unlike the other AlvorKit native libraries there is no `.Native` runtimes package - the OpenGL implementation ships with the platform's graphics driver. `GlBackend.Load` resolves every entry point at runtime through a proc loader such as `Glfw.GetProcAddress`, after the GL context is current. See [macOS OpenGL Decision](../../docs/MacOsOpenGLDecision.md) for why macOS continues using Apple's system OpenGL 4.1 driver rather than a bundled OpenGL-to-Metal translation layer.

`conf/bindgen.yml` pins the Khronos registry and reference-page commits used for
generation. `version/BINDING_REVISION` is the only OpenGL version marker file;
it produces package versions like `4.6.N`.
