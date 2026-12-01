# Graphics Coordinate Conventions

AlvorKit uses one consistent coordinate and texture convention across OpenGL
and Vulkan so game code, assets, and mesh UVs do not branch or flip per API.

## Images, Textures, And UVs

- **CPU images (`ImageData`, `RootPngs`, window icons, procedural pixel buffers):**
  Top-down row order. Row `0` is the top edge of the image.
- **Uploaded textures (`Texture`, `Texture2D`, `ITextureBackend.Upload`,
  `UploadRegion`, `CopyTextureRegions`):** Top-left storage (`TextureOrigin.TopLeft`).
  Row `0` of CPU pixel data maps directly to GPU texel row `0` and samples at
  `V = 0` on both OpenGL and Vulkan. Never flip pixel rows on upload.
- **2D canvas and `SpriteBatch`:** Top-left pixel origin (`(0, 0)` at top-left,
  `+Y` downward). Use `SpriteBatchFlip.Vertical` only for intentional visual
  mirroring, never to compensate for texture orientation.
- **3D mesh UVs:** Top-left UV origin (`(0, 0)` at top-left, `(0, 1)` at
  bottom-left, matching glTF 2.0, Vulkan, Direct3D, Metal, and WebGPU).

## Clip Space, Depth, And Viewports

- **Clip space `+Y` and winding:** Clip `+Y` points upward and front faces are
  counter-clockwise on both OpenGL and Vulkan. The Vulkan backend uses negative
  viewport height (`Height = -vpH`) to preserve clip `+Y` up and CCW winding.
- **Depth range:** Read `IGraphicsSession.DepthRange` (`NegativeOneToOne` on
  OpenGL, `ZeroToOne` on Vulkan) and pass it to `Perspective3D.ComputeMatrix` or
  `Mat4.CreatePerspectiveFieldOfView`.
- **Viewports and readback:** Backends translate top-left logical rectangles to
  API coordinates internally (for example `OpenGLGraphics2DBackend.ResolveGlViewport`)
  and return top-down RGBA bytes from `IFramebufferCapture.CaptureRgba`.

## Offscreen Render-Target Attachments

Because macOS remains on OpenGL 4.1 Core Profile (without `glClipControl`),
OpenGL framebuffers rasterize clip `+Y` (top of screen) into row `height - 1`
(`V = 1`), whereas Vulkan render targets with negative viewport height write
clip `+Y` into row `0` (`V = 0`).

AlvorKit isolates this single API difference with `TextureOrigin`:

- Tag OpenGL FBO color-attachment textures with `TextureOrigin.BottomLeft` when
  creating `OpenGLTextureBackend(gl, size, TextureOrigin.BottomLeft)`.
- `SpriteBatchWriter` inspects `texture.Origin` and inverts `V` automatically
  for `TextureOrigin.BottomLeft`, so drawing an offscreen render target through
  `SpriteBatch` requires no manual `SpriteBatchFlip.Vertical`.
- Custom shaders that sample an offscreen render target consult
  `IGraphicsSession.RenderTargetOrigin` (`BottomLeft` on OpenGL, `TopLeft` on
  Vulkan), mirroring how projection code consults `IGraphicsSession.DepthRange`.
