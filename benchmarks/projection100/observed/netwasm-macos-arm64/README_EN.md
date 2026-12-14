# projection100: NetWasm 0.17.0 vs. 0.16.1, Mono AOT and Native AOT on macOS arm64

**English** | [日本語](README.md)

The same C# code was built with NetWasm 0.16.1 and 0.17.0 and compared with Mono AOT and Native AOT on the same Mac.

"Mono AOT" is the .NET 11 Mono runtime compiled ahead of time for WASI with LLVMOnly (`dotnet.wasm`), run on the same Wasmtime as NetWasm. "Native AOT" is not Wasm; it runs natively on the Mac as a reference point.

- **Improvement over 0.16.1:** 0.17.0 was 12–54% faster than 0.16.1 in all eight scenarios. The largest gain was `domain` routing with the `dense` profile: 61.31 ms to 28.07 ms with 1 million events.
- **The scenario where Mono AOT was faster:** With `domain` routing, 1 million events and the `wide` profile, 0.17.0 cut the time from 146.24 ms to 122.44 ms. Mono AOT is still faster at 111.61 ms (Mono AOT / NetWasm 0.17.0 = 0.91×). Fifteen additional runs each gave the same result: medians of 113.95 ms for Mono AOT and 124.89 ms for 0.17.0.
- **The other seven scenarios:** 0.17.0 was 1.19–2.81× faster than Mono AOT. With `fanout` routing and the `dense` profile, it was also faster than Native AOT.
- **Memory and size:** Peak RSS was about the same as 0.16.1 and 13–36% of Mono AOT's. The `.wasm` file grew by 5.2%.

These measurements come from a different machine than the [0.16.1 results on Linux x64](../netwasm-linux-x64/README_EN.md), so the numbers are not directly comparable.

## Processing time (ms, lower is better)

Timing includes event generation and projection updates but excludes startup, shutdown, and validation. "Change" is the difference in time from 0.16.1 to 0.17.0. A Mono AOT / 0.17.0 ratio above 1 means NetWasm 0.17.0 was faster. Ratios and changes are calculated from medians before rounding.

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
