# projection100: Native AOT vs. Mono vs. NetWasm on Linux x64

**English** | [日本語](README.md)

> These results use NetWasm 0.16.1 with its default `Compact` garbage collector. NetWasm 0.17.0 was [measured on macOS arm64](../netwasm-macos-arm64/README_EN.md) and has not been rerun on this Linux host. On the Mac, switching to the `NetWasm` collector made NetWasm faster than Mono AOT in all eight scenarios, including `domain` routing, 1 million events and the `wide` profile, where Mono AOT wins in this table ([garbage collector and optimization settings](../netwasm-macos-arm64/README_EN.md#garbage-collector-and-optimization-settings)).

**Native AOT was fastest in all eight scenarios** when processing 100,000 or 1 million events with the same C# code.

- **Speed:** NetWasm was faster than Mono in seven of eight scenarios. The exception was `domain` routing with 1 million events and the `wide` profile: Mono took 227.69 ms versus 253.78 ms for NetWasm.
- **Memory:** NetWasm used less peak resident memory than Mono in all eight scenarios. With 1 million events and the `dense` profile, it also used less than Native AOT under both routing strategies.
- **Wasm file size:** The NetWasm `.wasm` file was 0.23 MiB, 97.5% smaller than Mono's 9.23 MiB file.

## Processing time (ms, lower is better)

Timing includes event generation and projection updates but excludes startup, shutdown, and validation. The last column divides Mono's median time by NetWasm's median time before rounding. A ratio above 1 means NetWasm was faster.

| Routing | Events | Profile | Native AOT | Mono | NetWasm | Mono / NetWasm |
|---|---:|---|---:|---:|---:|---:|
| fanout | 100,000 | dense | 13.20 | 32.14 | 17.90 | 1.80× |
| fanout | 100,000 | wide | 16.52 | 36.28 | 26.99 | 1.34× |
| fanout | 1,000,000 | dense | 99.79 | 284.07 | 181.25 | 1.57× |
| fanout | 1,000,000 | wide | 208.30 | 364.22 | 332.18 | 1.10× |
| domain | 100,000 | dense | 8.63 | 17.51 | 10.15 | 1.73× |
| domain | 100,000 | wide | 11.71 | 22.08 | 18.48 | 1.19× |
| domain | 1,000,000 | dense | 54.35 | 152.46 | 105.53 | 1.44× |
| domain | 1,000,000 | wide | 159.99 | **227.69** | 253.78 | **0.90×** |

## Peak RSS (MiB, lower is better)

Linux `wait4` reports the peak resident set size (`ru_maxrss`) of the entire process. For Wasm, this includes Wasmtime, not just the managed heap.

| Routing | Events | Profile | Native AOT | Mono | NetWasm |
|---|---:|---|---:|---:|---:|
| fanout | 100,000 | dense | 16.09 | 86.98 | 19.95 |
| fanout | 100,000 | wide | 21.12 | 86.80 | 24.79 |
| fanout | 1,000,000 | dense | 27.27 | 86.79 | **22.42** |
| fanout | 1,000,000 | wide | 69.23 | 128.50 | 74.85 |
| domain | 100,000 | dense | 16.14 | 86.89 | 19.78 |
| domain | 100,000 | wide | 21.11 | 86.80 | 24.67 |
| domain | 1,000,000 | dense | 27.23 | 86.81 | **22.60** |
| domain | 1,000,000 | wide | 69.30 | 128.59 | 74.87 |

## Wasm file size (uncompressed)

These are the sizes of the `.wasm` files passed to Wasmtime in the original benchmark. Each implementation used the same file across all eight scenarios.

| Implementation | File | Bytes | MiB |
|---|---|---:|---:|
| Mono | `dotnet.wasm` | 9,679,084 | 9.23 |
| NetWasm | `ProjectionNetWasm.wasm` | 244,919 | 0.23 |

The comparison covers the `.wasm` files only, not the full distributions. It excludes companion files and Wasmtime itself. Native AOT is not listed because it does not produce a `.wasm` file.

## Measurement conditions and raw data

The [raw samples (CSV)](samples.csv) include the checksum (`sink`), processing times (100 ns units), and peak RSS (KiB) for each configuration. The tables show the median of five runs per metric, divided by 10,000 for milliseconds or 1,024 for MiB and rounded to two decimal places. Time and RSS were measured in separate runs, so matching sample numbers do not identify the same process.

`fanout` sends each event to all 10 projections. `domain` sends it only to the matching projection. The `dense` profile grows the history of one state per domain, while `wide` increases the number of states by switching to a new aggregate every 100 events. All runs used `indexed-append` updates.

| Implementation | Build and runtime settings |
|---|---|
| Native AOT | .NET SDK 11.0.100, runtime 11.0.0, Speed, native ISA |
| Mono | .NET SDK 11.0.100, wasi-experimental, LLVMOnly AOT, SIMD, `-O3`, WASI 0.2. The benchmark applied the [compatibility fixes](../../../wasi_support.py) and verified AOT compilation. |
| NetWasm | SDK 0.16.1, `net10.0-netwasm`, Release, O3, WASI 0.3 |

- **Host:** Linux x86-64, AMD EPYC 9V74, 2 vCPUs on a shared host, 2026-12-13 UTC. Both Wasm builds ran on Wasmtime 48.0.11 with `-O opt-level=2`.
- **Source:** All three builds used the same `Program.cs` produced by [generate.py at the benchmark revision](https://github.com/tomohisa/CSharpUnionPlayground/blob/fd0f82da8b565dbdb6cc20c028f6e2b60e1a8264/benchmarks/projection100/generate.py). SHA-256: `7b3174f2f776386d4285f9c09850bbb4c2f1ea6ef1dcdd260f29369cccfa8d99`.
- **Procedure:** A separate driver, rather than the repository's standard runner, randomized the order of implementations and started a fresh process for each run without warm-up. Every run matched the Python reference implementation on checksum, state count, total history entries, maximum history length, and ignored event count.

Load on the shared host can vary, and the SDK and WASI versions differ. These results compare the configurations above, not the runtimes in isolation. The benchmark did not measure JSON round trips.
