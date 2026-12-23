# Tree rendering · local development only

Local Windows measurements in milliseconds, 960 × 540. OpenGL reported AMD Radeon RX 7600, 4.6 compatibility. The same Brush Lab Area fixture provided tree artwork in both versions. Measurements include rendering to memory, excluding display presentation. System scheduling varies.

| Trees | Fade scripts | Edit draw | Play tick interval | Play logic | SDK GDI+ draw | SDK OpenGL draw |
|---|---|---|---|---|---|---|
| 5 | 0 | 13.85 → 2.37 | 29.01 → 20.77 | .021 → .023 | 3.001 → 2.159 | 2.948 → 3.024 |
| 5 | 5 | 13.73 → 2.43 | 30.47 → 20.15 | .024 → .026 | 2.667 → 2.418 | 2.962 → 2.964 |
| 250 | 0 | 300.42 → 14.56 | 32.96 → 20.39 | .157 → .159 | 16.087 → 15.247 | 4.251 → 4.209 |
| 250 | 250 | 318.40 → 15.16 | 30.65 → 21.00 | .387 → .259 | 20.422 → 20.453 | 4.130 → 4.147 |

First value is 0.1.15. Second value is the local development build. EditorBench uses a hidden Studio, 32 edit draws after 8 warmup draws, then 48 timed WinForms ticks with one synchronous offscreen paint each. Its message pump includes Sleep(1). The harness clears unrelated script links before attaching the included component. TreeBench uses Game2D with 80 frames after 12 warmups, stepping 16 ms each. Fade is attached per tree and only occluding trees change opacity. Test data in Evidence/editor-0.1.15.log, editor-cache-0.2-dev.log and paired-*.log. The earlier unpaired scripted 250-tree GDI+ draw measured 22.054 ms. Avoid comparing runs with simultaneous compilation.

The largest improvement came from caching scaled editor sprites (up to 256 entries or 16 MiB of scaled pixels, rounded to display pixels). Rotated, mirrored or faded sprites use the original path. Script membership checks use a set for larger scenes. The play timer requests 8 ms instead of 16 ms for scenes without legacy or built-in keyboard controllers. Actual cadence depends on Windows. Scripts should use delta time. GPU readback remains synchronous. The SDK measurements show little change to OpenGL or dense faded GDI+ rendering. No claim of measured monitor FPS or exported-game FPS.
