# projection100：NetWasm 0.17.0 と 0.16.1・Mono AOT・Native AOT の比較（macOS arm64）

[English](README_EN.md) | **日本語**

同じ C# コードを NetWasm 0.16.1 と 0.17.0 でビルドし、Mono AOT・Native AOT と同じ Mac で比較しました。

「Mono AOT」は、.NET 11 の Mono ランタイムを LLVMOnly で事前コンパイルした WASI 版（`dotnet.wasm`）です。NetWasm と同じ Wasmtime で実行しました。「Native AOT」は Wasm ではなく、Mac 上でネイティブに実行した参考値です。

- **0.16.1 からの改善：** 0.17.0 は全 8 条件で 0.16.1 より 12〜54% 短縮しました。最も大きく改善したのは `domain`・`dense` で、100 万件では 61.31 ms から 28.07 ms になりました。
- **Mono AOT に負けていた条件：** `domain`・100 万件・`wide` は 146.24 ms から 122.44 ms に短縮しましたが、Mono AOT の 111.61 ms をまだ上回っています（Mono AOT / NetWasm 0.17.0 = 0.91×）。追加で各 15 回測っても、中央値は Mono AOT 113.95 ms、0.17.0 124.89 ms でした。
- **ほかの 7 条件：** 0.17.0 は Mono AOT より 1.19〜2.81 倍高速でした。`fanout`・`dense` では Native AOT より高速でした。
- **メモリ・サイズ：** ピーク RSS は 0.16.1 とほぼ同じで、Mono AOT の 13〜36% でした。`.wasm` ファイルは 5.2% 大きくなりました。

[Linux x64 での 0.16.1 の結果](../netwasm-linux-x64/README.md)とは別のマシンでの計測で、数値は直接比較できません。

## 処理時間（ms、短いほど高速）

イベント生成とプロジェクション更新の時間です。起動・終了・検証は含みません。「変化」は 0.16.1 から 0.17.0 への時間の増減です。Mono AOT / 0.17.0 は 1 倍を超えると NetWasm 0.17.0 が高速です。倍率と変化率は丸める前の中央値から計算しました。

| 配送 | 件数 | 状態 | Native AOT | Mono AOT | NetWasm 0.16.1 | NetWasm 0.17.0 | 変化 | Mono AOT / 0.17.0 |
|---|---:|---|---:|---:|---:|---:|---:|---:|
| fanout | 10万 | dense | 9.81 | 17.37 | 9.78 | 7.17 | -26.6% | 2.42× |
| fanout | 10万 | wide | 12.37 | 18.88 | 14.31 | 12.60 | -12.0% | 1.50× |
| fanout | 100万 | dense | 90.92 | 155.40 | 101.19 | 69.21 | -31.6% | 2.25× |
| fanout | 100万 | wide | 147.48 | 197.53 | 191.74 | 166.19 | -13.3% | 1.19× |
| domain | 10万 | dense | 2.25 | 8.31 | 5.64 | 2.95 | -47.6% | 2.81× |
| domain | 10万 | wide | 4.98 | 10.74 | 10.15 | 8.03 | -20.9% | 1.34× |
| domain | 100万 | dense | 18.00 | 72.38 | 61.31 | 28.07 | -54.2% | 2.58× |
| domain | 100万 | wide | 77.16 | **111.61** | 146.24 | 122.44 | -16.3% | **0.91×** |

### wide・100 万件の追加計測（各 15 回）

差を確かめるため、Mono AOT と NetWasm の 2 バージョンを各 15 回、順序をランダムにして追加で測りました。

| 配送 | Mono AOT | NetWasm 0.16.1 | NetWasm 0.17.0 | 0.17.0 の最速値 |
|---|---:|---:|---:|---:|
| domain | **113.95** | 149.13 | 124.89 | 116.60 |
| fanout | 198.77 | 192.28 | **167.42** | 159.58 |

`domain` では 0.17.0 の最速値も Mono AOT の最速値 110.26 ms に届きませんでした。

## ピーク RSS（MiB、小さいほど省メモリ）

macOS の `wait4` で取得した `ru_maxrss`（バイト単位）です。Wasm では Wasmtime を含むプロセス全体の最大常駐メモリです。macOS と Linux では値の傾向が異なるため、Linux の結果とは比較しないでください。

| 配送 | 件数 | 状態 | Native AOT | Mono AOT | NetWasm 0.16.1 | NetWasm 0.17.0 |
|---|---:|---|---:|---:|---:|---:|
| fanout | 10万 | dense | 17.14 | 114.25 | 14.70 | 14.64 |
| fanout | 10万 | wide | 21.91 | 121.59 | 19.52 | 18.77 |
| fanout | 100万 | dense | 20.06 | 116.61 | 17.27 | 17.33 |
| fanout | 100万 | wide | 70.22 | 185.62 | 69.84 | 67.48 |
| domain | 10万 | dense | 17.12 | 114.34 | 14.64 | 14.70 |
| domain | 10万 | wide | 21.91 | 121.59 | 19.47 | 18.78 |
| domain | 100万 | dense | 20.03 | 116.75 | 17.27 | 17.36 |
| domain | 100万 | wide | 70.27 | 185.62 | 69.83 | 67.48 |

## Wasm ファイルサイズ（非圧縮）

| 実装 | ファイル | バイト | MiB |
|---|---|---:|---:|
| Mono AOT | `dotnet.wasm` | 9,678,892 | 9.23 |
| NetWasm 0.16.1 | `Projection.wasm` | 244,919 | 0.23 |
| NetWasm 0.17.0 | `Projection.wasm` | 257,626 | 0.25 |

## 測定条件と生データ

[全測定値（CSV）](samples.csv)には各条件のチェックサム（`sink`）、時間（100 ns 単位）、ピーク RSS（バイト）を、[追加計測（CSV）](wide-1m-confirmation.csv)には各 15 回の時間を収録しています。各 5 回の中央値をそれぞれ 10,000 と 1,048,576 で割り、小数第 2 位まで表示しました。CSV の `engine` 列の `Mono` は Mono AOT を指します。時間と RSS は別系列で、同じ番号でも同一実行ではありません。

`fanout`・`domain`・`dense`・`wide` の意味は [Linux x64 の結果ページ](../netwasm-linux-x64/README.md#測定条件と生データ)を参照してください。更新方式はすべて `indexed-append` です。

| 実装 | ビルド・実行条件 |
|---|---|
| Native AOT | .NET SDK 11.0.100、ランタイム 11.0.0、`osx-arm64`、Speed、native ISA |
| Mono AOT | .NET SDK 11.0.100、wasi-experimental、LLVMOnly AOT、SIMD、`-O3`、WASI 0.2。[互換対応](../../../wasi_support.py)と wasi-sdk 33 でビルドし AOT を確認 |
| NetWasm 0.16.1 / 0.17.0 | `netwasm-app` テンプレート、`net10.0-netwasm`、Release、`NetWasmOptimization=O3`、WASI 0.3。両バージョンで SDK のバージョン以外は同じ設定 |

- 2026-12-14 UTC、macOS 27.2.1、Apple M4 Max（16 コア）、メモリ 128 GiB。Wasm はすべて Wasmtime 48.0.11（`-O opt-level=2`）で実行しました。
- 生成した `Program.cs` は Linux の計測と同一です。SHA-256：`7b3174f2f776386d4285f9c09850bbb4c2f1ea6ef1dcdd260f29369cccfa8d99`。
- 実装の実行順をランダム化し、ウォームアップなしで毎回独立したプロセスを起動しました。全実行でチェックサム・状態数・履歴数・最大履歴長・無視数を Python 参照実装と照合しました。

計測中はほかのアプリケーションが動いており、ロードアベレージは 16 コアに対して 13〜15 でした。この負荷による変動があり、ランタイム単体の差を示すものではありません。JSON の往復処理は測定していません。
