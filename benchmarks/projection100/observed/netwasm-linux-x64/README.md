# projection100：Native AOT・Mono・NetWasm の比較（Linux x64）

[English](README_EN.md) | **日本語**

> NetWasm 0.16.1 での結果で、NetWasm は既定の `Compact` GC です。0.17.0 は [macOS arm64 で計測](../netwasm-macos-arm64/README.md)し、この Linux ホストでは再計測していません。Mac では GC を `NetWasm` に変えると、この表で Mono AOT が速い `domain`・100 万件・`wide` も含め、全 8 条件で Mono AOT を上回りました（[GC と最適化設定の比較](../netwasm-macos-arm64/README.md#gc-と最適化設定の比較)）。

同じ C# コードで 10 万件・100 万件のイベントを処理したところ、**全 8 条件で Native AOT の処理時間が最短**でした。

- **速度：** Wasm 同士では 8 条件中 7 条件で NetWasm が高速でした。例外は `domain`・100 万件・`wide` で、Mono が 227.69 ms、NetWasm が 253.78 ms でした。
- **メモリ：** 全 8 条件で NetWasm のピーク RSS は Mono を下回りました。100 万件の `dense` では、どちらの配送方式でも Native AOT を下回りました。
- **Wasm ファイルサイズ：** NetWasm は 0.23 MiB、Mono は 9.23 MiB で、NetWasm の `.wasm` ファイルは 97.5% 小さくなりました。

## 処理時間（ms、短いほど高速）

イベント生成とプロジェクション更新の時間です。起動・終了・検証は含みません。倍率は丸める前の Mono の中央値を NetWasm の中央値で割った値で、1 倍を超えると NetWasm が高速です。

| 配送 | 件数 | 状態 | Native AOT | Mono | NetWasm | Mono / NetWasm |
|---|---:|---|---:|---:|---:|---:|
| fanout | 10万 | dense | 13.20 | 32.14 | 17.90 | 1.80× |
| fanout | 10万 | wide | 16.52 | 36.28 | 26.99 | 1.34× |
| fanout | 100万 | dense | 99.79 | 284.07 | 181.25 | 1.57× |
| fanout | 100万 | wide | 208.30 | 364.22 | 332.18 | 1.10× |
| domain | 10万 | dense | 8.63 | 17.51 | 10.15 | 1.73× |
| domain | 10万 | wide | 11.71 | 22.08 | 18.48 | 1.19× |
| domain | 100万 | dense | 54.35 | 152.46 | 105.53 | 1.44× |
| domain | 100万 | wide | 159.99 | **227.69** | 253.78 | **0.90×** |

## ピーク RSS（MiB、小さいほど省メモリ）

Linux の `wait4` で取得した `ru_maxrss` です。Wasm では Wasmtime を含むプロセス全体の最大常駐メモリで、マネージドヒープだけの使用量ではありません。

| 配送 | 件数 | 状態 | Native AOT | Mono | NetWasm |
|---|---:|---|---:|---:|---:|
| fanout | 10万 | dense | 16.09 | 86.98 | 19.95 |
| fanout | 10万 | wide | 21.12 | 86.80 | 24.79 |
| fanout | 100万 | dense | 27.27 | 86.79 | **22.42** |
| fanout | 100万 | wide | 69.23 | 128.50 | 74.85 |
| domain | 10万 | dense | 16.14 | 86.89 | 19.78 |
| domain | 10万 | wide | 21.11 | 86.80 | 24.67 |
| domain | 100万 | dense | 27.23 | 86.81 | **22.60** |
| domain | 100万 | wide | 69.30 | 128.59 | 74.87 |

## Wasm ファイルサイズ（非圧縮）

元の計測で Wasmtime に渡した `.wasm` ファイルのサイズです。各実装は全 8 条件で同じファイルを使用しました。

| 実装 | ファイル | バイト | MiB |
|---|---|---:|---:|
| Mono | `dotnet.wasm` | 9,679,084 | 9.23 |
| NetWasm | `ProjectionNetWasm.wasm` | 244,919 | 0.23 |

同梱ファイルや Wasmtime 本体は含まないため、配布物全体のサイズとは異なります。Native AOT は `.wasm` を生成しないため、この比較の対象外です。

## 測定条件と生データ

[全測定値（CSV）](samples.csv)には各条件のチェックサム（`sink`）、時間（100 ns 単位）、ピーク RSS（KiB）を収録しています。各 5 回の中央値をそれぞれ 10,000 と 1,024 で割り、小数第 2 位まで表示しました。時間と RSS は別系列で、同じ番号でも同一実行ではありません。

`fanout` は全 10 プロジェクションに、`domain` は該当する 1 個だけにイベントを渡します。`dense` はドメインごとに 1 状態の履歴を伸ばし、`wide` は 100 イベントごとに新しい集約に切り替えて状態数を増やします。更新方式はすべて `indexed-append` です。

| 実装 | ビルド・実行条件 |
|---|---|
| Native AOT | .NET SDK 11.0.100、ランタイム 11.0.0、Speed、native ISA |
| Mono | .NET SDK 11.0.100、wasi-experimental、LLVMOnly AOT、SIMD、`-O3`、WASI 0.2。[互換対応](../../../wasi_support.py)を適用し AOT を確認 |
| NetWasm | SDK 0.16.1、`net10.0-netwasm`、Release、O3、WASI 0.3 |

- 2026-12-13 UTC、Linux x86-64、AMD EPYC 9V74、共有ホストの 2 vCPU。Wasm は両方とも Wasmtime 48.0.11（`-O opt-level=2`）で実行しました。
- [測定時の generate.py](https://github.com/tomohisa/CSharpUnionPlayground/blob/fd0f82da8b565dbdb6cc20c028f6e2b60e1a8264/benchmarks/projection100/generate.py) が生成した同一の `Program.cs` を使用しました。SHA-256：`7b3174f2f776386d4285f9c09850bbb4c2f1ea6ef1dcdd260f29369cccfa8d99`。
- 既存ランナーとは別のドライバーで実装の実行順をランダム化し、ウォームアップなしで毎回独立したプロセスを起動しました。全実行でチェックサム・状態数・履歴数・最大履歴長・無視数を Python 参照実装と照合しました。

共有ホストの負荷による変動があり、SDK や WASI のバージョンも異なります。この結果は上記の構成での比較で、ランタイム単体の差を示すものではありません。JSON の往復処理は測定していません。
