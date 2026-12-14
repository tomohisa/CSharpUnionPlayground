# projection100: NetWasm 0.17.0 vs. 0.16.1, Mono AOT and Native AOT on macOS arm64

**English** | [日本語](README.md)

The same C# code was built with NetWasm 0.16.1 and 0.17.0 and compared with Mono AOT and Native AOT on the same Mac.

"Mono AOT" is the .NET 11 Mono runtime compiled ahead of time for WASI with LLVMOnly (`dotnet.wasm`), run on the same Wasmtime as NetWasm. "Native AOT" is not Wasm; it runs natively on the Mac as a reference point.

- **Garbage collector (the largest effect):** Switching NetWasm from the default `Compact` collector to `NetWasm` made it 1.62–3.82× faster than Mono AOT in all eight scenarios. In the scenario Mono AOT used to win, `domain` routing with 1 million events and the `wide` profile, the time dropped from 125.52 ms to 70.37 ms, below Mono AOT's 113.98 ms and Native AOT's 77.55 ms. See [Garbage collector and optimization settings](#garbage-collector-and-optimization-settings).
- **Improvement over 0.16.1:** 0.17.0 was 12–54% faster than 0.16.1 in all eight scenarios. The largest gain was `domain` routing with the `dense` profile: 61.31 ms to 28.07 ms with 1 million events.
- **The scenario where Mono AOT was faster with the default collector:** With `domain` routing, 1 million events and the `wide` profile, 0.17.0 cut the time from 146.24 ms to 122.44 ms. With the default `Compact` collector, Mono AOT is still faster at 111.61 ms (Mono AOT / NetWasm 0.17.0 = 0.91×). Fifteen additional runs each gave the same result: medians of 113.95 ms for Mono AOT and 124.89 ms for 0.17.0.
- **The other seven scenarios:** 0.17.0 was 1.19–2.81× faster than Mono AOT. With `fanout` routing and the `dense` profile, it was also faster than Native AOT.
- **Memory and size:** Peak RSS was about the same as 0.16.1 and 13–36% of Mono AOT's. The `.wasm` file grew by 5.2%.

These measurements come from a different machine than the [0.16.1 results on Linux x64](../netwasm-linux-x64/README_EN.md), so the numbers are not directly comparable.

## Processing time (ms, lower is better)

Timing includes event generation and projection updates but excludes startup, shutdown, and validation. Both NetWasm versions use the default `Compact` collector. "Change" is the difference in time from 0.16.1 to 0.17.0. A Mono AOT / 0.17.0 ratio above 1 means NetWasm 0.17.0 was faster. Ratios and changes are calculated from medians before rounding.

| Routing | Events | Profile | Native AOT | Mono AOT | NetWasm 0.16.1 | NetWasm 0.17.0 | Change | Mono AOT / 0.17.0 |
|---|---:|---|---:|---:|---:|---:|---:|---:|
| fanout | 100,000 | dense | 9.81 | 17.37 | 9.78 | 7.17 | -26.6% | 2.42× |
| fanout | 100,000 | wide | 12.37 | 18.88 | 14.31 | 12.60 | -12.0% | 1.50× |
| fanout | 1,000,000 | dense | 90.92 | 155.40 | 101.19 | 69.21 | -31.6% | 2.25× |
| fanout | 1,000,000 | wide | 147.48 | 197.53 | 191.74 | 166.19 | -13.3% | 1.19× |
| domain | 100,000 | dense | 2.25 | 8.31 | 5.64 | 2.95 | -47.6% | 2.81× |
| domain | 100,000 | wide | 4.98 | 10.74 | 10.15 | 8.03 | -20.9% | 1.34× |
| domain | 1,000,000 | dense | 18.00 | 72.38 | 61.31 | 28.07 | -54.2% | 2.58× |
| domain | 1,000,000 | wide | 77.16 | **111.61** | 146.24 | 122.44 | -16.3% | **0.91×** |

### Additional runs for `wide` with 1 million events (15 each)

To confirm the difference, Mono AOT and both NetWasm versions were run 15 more times each, in random order.

| Routing | Mono AOT | NetWasm 0.16.1 | NetWasm 0.17.0 | Fastest 0.17.0 run |
|---|---:|---:|---:|---:|
| domain | **113.95** | 149.13 | 124.89 | 116.60 |
| fanout | 198.77 | 192.28 | **167.42** | 159.58 |

With `domain` routing, even the fastest 0.17.0 run was slower than Mono AOT's fastest run of 110.26 ms.

## Peak RSS (MiB, lower is better)

macOS `wait4` reports the peak resident set size (`ru_maxrss`, in bytes) of the entire process. For Wasm, this includes Wasmtime. RSS behaves differently on macOS and Linux, so do not compare these values with the Linux results.

| Routing | Events | Profile | Native AOT | Mono AOT | NetWasm 0.16.1 | NetWasm 0.17.0 |
|---|---:|---|---:|---:|---:|---:|
| fanout | 100,000 | dense | 17.14 | 114.25 | 14.70 | 14.64 |
| fanout | 100,000 | wide | 21.91 | 121.59 | 19.52 | 18.77 |
| fanout | 1,000,000 | dense | 20.06 | 116.61 | 17.27 | 17.33 |
| fanout | 1,000,000 | wide | 70.22 | 185.62 | 69.84 | 67.48 |
| domain | 100,000 | dense | 17.12 | 114.34 | 14.64 | 14.70 |
| domain | 100,000 | wide | 21.91 | 121.59 | 19.47 | 18.78 |
| domain | 1,000,000 | dense | 20.03 | 116.75 | 17.27 | 17.36 |
| domain | 1,000,000 | wide | 70.27 | 185.62 | 69.83 | 67.48 |

## Wasm file size (uncompressed)

| Implementation | File | Bytes | MiB |
|---|---|---:|---:|
| Mono AOT | `dotnet.wasm` | 9,678,892 | 9.23 |
| NetWasm 0.16.1 | `Projection.wasm` | 244,919 | 0.23 |
| NetWasm 0.17.0 | `Projection.wasm` | 257,626 | 0.25 |

## Garbage collector and optimization settings

NetWasm 0.17.0 was rebuilt with different garbage collectors and optimization settings and measured again against Mono AOT and Native AOT on the same Mac. These runs come from a separate session; the default `Compact` results closely match the 0.17.0 results above.

According to NetWasm's [garbage collector guide](https://github.com/zion-sati/NetWasm/blob/main/docs/runtime-garbage-collection.md), the default `Compact` collector favors size. `NetWasm` is a non-generational collector that favors speed, and `NetWasmGen` adds generational collection to it. The `wide` profile keeps 100,000 states alive until the end at 1 million events, so it depends on the collector the most.

### Processing time (ms, lower is better)

"Native AOT (inlining)" raises the limits of Native AOT's inlining policy. A Mono AOT / NetWasm GC ratio above 1 means the `NetWasm` collector was faster.

| Routing | Events | Profile | Native AOT | Native AOT (inlining) | Mono AOT | NetWasm Compact (default) | NetWasm GC | NetWasmGen | Mono AOT / NetWasm GC |
|---|---:|---|---:|---:|---:|---:|---:|---:|---:|
| fanout | 100,000 | dense | 9.57 | 9.46 | 16.79 | 7.13 | 6.65 | 6.64 | 2.53× |
| fanout | 100,000 | wide | 12.37 | 12.32 | 19.55 | 12.25 | 8.05 | 7.70 | 2.43× |
| fanout | 1,000,000 | dense | 90.59 | 91.23 | 155.76 | 69.30 | 61.88 | 62.19 | 2.52× |
| fanout | 1,000,000 | wide | 146.24 | 148.85 | 197.03 | 166.61 | 115.01 | 112.88 | 1.71× |
| domain | 100,000 | dense | 2.28 | 2.29 | 8.77 | 2.95 | 2.30 | 2.39 | 3.82× |
| domain | 100,000 | wide | 4.99 | 5.03 | 11.28 | 7.95 | 3.53 | 3.69 | 3.20× |
| domain | 1,000,000 | dense | 18.75 | 18.30 | 72.46 | 28.62 | 20.14 | 21.12 | 3.60× |
| domain | 1,000,000 | wide | 77.55 | 78.24 | 113.98 | 125.52 | **70.37** | 74.04 | **1.62×** |

- The `NetWasm` collector was 7–56% faster than `Compact` and faster than Mono AOT in all eight scenarios. It was also faster than Native AOT, except with `domain` routing and the `dense` profile.
- The differences between the `NetWasm` collector and `NetWasmGen` were small in every scenario.
- Relaxing Native AOT's inlining policy changed its times by −2.4% to +1.8%, within run-to-run variation.

### Additional runs for `wide` with 1 million events (15 each)

Each collector, with and without extra heap and Binaryen settings, was run 15 times in random order.

| Configuration | domain median | domain min | domain max | fanout median |
|---|---:|---:|---:|---:|
| Native AOT | 77.05 | 74.46 | 81.49 | 148.38 |
| Mono AOT | 113.64 | 108.94 | 119.04 | 199.17 |
| NetWasm Compact (default) | 123.61 | 117.65 | 131.92 | 166.68 |
| NetWasm GC | **70.91** | 67.50 | 73.56 | 114.81 |
| NetWasmGen | 72.14 | 67.85 | 77.06 | 116.00 |
| NetWasm GC + 64 MiB initial heap | 71.07 | 64.87 | 73.07 | **113.69** |
| NetWasmGen + 64 MiB initial heap | 71.48 | 70.16 | 74.04 | 114.64 |
| NetWasmGen + extra Binaryen passes | 72.82 | 67.66 | 74.33 | 114.68 |

With `domain` routing, even the slowest `NetWasm` collector run (73.56 ms) beat the fastest Mono AOT run (108.94 ms). A larger initial heap and extra Binaryen passes stayed within 2% of the collector change alone, so they showed no measurable benefit.

### Peak RSS (MiB, lower is better)

| Routing | Events | Profile | Native AOT | Native AOT (inlining) | Mono AOT | NetWasm Compact (default) | NetWasm GC | NetWasmGen |
|---|---:|---|---:|---:|---:|---:|---:|---:|
| fanout | 100,000 | dense | 17.09 | 17.12 | 114.42 | 14.67 | 18.09 | 18.30 |
| fanout | 100,000 | wide | 21.88 | 21.94 | 123.69 | 18.86 | 20.34 | 20.44 |
| fanout | 1,000,000 | dense | 20.00 | 20.06 | 116.86 | 17.25 | 21.16 | 20.80 |
| fanout | 1,000,000 | wide | 70.20 | 70.23 | 187.73 | 67.48 | 72.70 | 73.06 |
| domain | 100,000 | dense | 17.09 | 17.16 | 116.38 | 14.67 | 18.14 | 18.30 |
| domain | 100,000 | wide | 21.91 | 21.92 | 122.48 | 18.75 | 20.28 | 20.44 |
| domain | 1,000,000 | dense | 20.02 | 20.05 | 116.67 | 17.33 | 21.12 | 20.77 |
| domain | 1,000,000 | wide | 70.25 | 70.28 | 186.12 | 67.52 | 72.72 | 73.09 |

The `NetWasm` collector used 1.5–5.2 MiB more than `Compact`, but only 16–39% of Mono AOT's peak RSS.

### File sizes and settings

| Configuration | Settings | File size (bytes) |
|---|---|---:|
| NetWasm Compact (default) | None | 257,626 |
| NetWasm GC | `NetWasmGarbageCollector=NetWasm` | 260,470 |
| NetWasmGen | `NetWasmGarbageCollector=NetWasmGen` | 270,274 |
| 64 MiB initial heap | Adds `NetWasmInitialHeapSizeBytes=67108864` | 260,471 (GC) / 270,275 (Gen) |
| Extra Binaryen passes | Adds `NetWasmOptimizerLowMemoryUnused=true` and `NetWasmOptimizerConverge=true` | 266,786 (Gen) |
| Native AOT (inlining) | Adds `IlcArg` items `--codegenopt:JitExtDefaultPolicyMaxIL=0x400`, `JitExtDefaultPolicyMaxBB=20` and `JitExtDefaultPolicyProfScale=0x60` | 1,865,304 (1,848,824 with Speed only) |

All NetWasm builds use `NetWasmOptimization=O3`. `OptimizationPreference=Speed` and `.mibc` profiles are settings for .NET's JIT and ILC (Native AOT); NetWasm's [configuration reference](https://github.com/zion-sati/NetWasm/blob/main/docs/configuration.md) has no equivalent. At `O3`, NetWasm already inlines whatever pays for speed. Its only inlining controls are on/off and how it treats `AggressiveInlining`; this source has no `AggressiveInlining` attributes, so those were not measured.

### Measurement conditions for this comparison

The [raw samples (CSV)](gc-tuning-samples.csv) and [additional runs (CSV)](gc-tuning-wide-1m.csv) contain times (100 ns units) and peak RSS (bytes). In this comparison, time and RSS come from the same process. In the CSV `engine` column, `Mono` means Mono AOT, `Native inline-policy` means Native AOT (inlining), and `NetWasm 0.17.0 NetWasm` means the `NetWasm` collector.

- Measured on 2026-12-14 UTC with the same Mac, SDKs, Wasmtime and source as above, with a load average of 11–17 on 16 cores.
- Wasmtime's default compilation cache was primed by running each build once before measuring, because the first run's compilation inflates RSS. Processing times never include compilation.
- The order of implementations was randomized, and each run started a fresh process. Every run matched the Python reference implementation.

## Measurement conditions and raw data

The [raw samples (CSV)](samples.csv) include the checksum (`sink`), processing times (100 ns units) and peak RSS (bytes) for each configuration. The [additional runs (CSV)](wide-1m-confirmation.csv) include all 15 times per implementation. The tables show the median of five runs per metric, divided by 10,000 for milliseconds or 1,048,576 for MiB and rounded to two decimal places. In the CSV `engine` column, `Mono` means Mono AOT. Time and RSS were measured in separate runs, so matching sample numbers do not identify the same process.

See the [Linux x64 results](../netwasm-linux-x64/README_EN.md#measurement-conditions-and-raw-data) for what `fanout`, `domain`, `dense` and `wide` mean. All runs used `indexed-append` updates.

| Implementation | Build and runtime settings |
|---|---|
| Native AOT | .NET SDK 11.0.100, runtime 11.0.0, `osx-arm64`, Speed, native ISA |
| Mono AOT | .NET SDK 11.0.100, wasi-experimental, LLVMOnly AOT, SIMD, `-O3`, WASI 0.2. Built with the [compatibility fixes](../../../wasi_support.py) and wasi-sdk 33; AOT compilation verified. |
| NetWasm 0.16.1 / 0.17.0 | `netwasm-app` template, `net10.0-netwasm`, Release, `NetWasmOptimization=O3`, WASI 0.3. Only the SDK version differs between the two builds. |

- **Host:** macOS 27.2.1, Apple M4 Max (16 cores), 128 GiB of memory, 2026-12-14 UTC. All Wasm builds ran on Wasmtime 48.0.11 with `-O opt-level=2`.
- **Source:** The generated `Program.cs` is identical to the one used on Linux. SHA-256: `7b3174f2f776386d4285f9c09850bbb4c2f1ea6ef1dcdd260f29369cccfa8d99`.
- **Procedure:** The order of implementations was randomized, and each run started a fresh process without warm-up. Every run matched the Python reference implementation on checksum, state count, total history entries, maximum history length, and ignored event count.

Other applications were running during the measurements, with a load average of 13–15 on 16 cores. Results can vary with that load, and they compare the configurations above, not the runtimes in isolation. The benchmark did not measure JSON round trips.
