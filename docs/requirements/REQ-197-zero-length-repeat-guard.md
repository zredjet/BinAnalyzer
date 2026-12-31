# REQ-197: 0 バイトの要素が続く繰り返しを打ち切る

## メタ情報

| 項目 | 値 |
|---|---|
| ステータス | done |
| 優先度 | 中 |
| 依存 | なし（REQ-160 の壊れた入力への防御の続き） |
| 作成日 | 2026-09-25 |
| 更新日 | 2026-09-25 |

## 背景・動機

繰り返しには、壊れた入力で止まらなくなるのを防ぐガードがある（REQ-160）。**位置が進まない要素で打ち切る** ガードは、要素がエラーを含むとき（`ContainsError`）だけ働く。要素が **0 バイトで成功する** と打ち切らないので、壊れた要素数（数十億）の `repeat_count` がそのまま回り続ける。

REQ-188 の Parquet の見直しで、ファズ（変異した入力）がタイムアウトした。Thrift のリストの要素数が `FF FF …` の可変長整数（とても大きな数）になり、型の分からない要素（残りを全部読む `thrift_unknown`）の後ろの要素がすべて 0 バイトで成功して、ループが終わらなかった。定義の側で要素数を残りのバイト数で抑えて避けた（`repeat_count: "{count <= remaining ? count : remaining}"`）が、0 バイトになりうる要素を持つ定義はほかにもある。

- 値が 0 バイトのこともある要素（SQLite の NULL・定数の列、MessagePack の nil、CBOR の単純値、virtual だけの struct）
- 条件で読むか決める要素（`if:` が偽のフィールドだけの struct）

`repeat_max` / `--max-repeat` で上限を付けられるが、既定は無く、定義を書くときに 0 バイトの要素の可能性に気付くのは難しい。

## 機能要件

### 変更する既存機能

- [x] **0 バイトの要素が一定数続いたら、繰り返しを打ち切る**（`repeat_count` / `repeat: eof` / `repeat_until` / `repeat_while`）。打ち切った配列は既存のガードと同じく `truncated` と理由を持つ
- [x] 上限の既定値（65536）と、`DecodeOptions.MaxZeroLengthElements` で変える手段
- [x] 要素ごとの seek（`_index` を使う seek）の要素は対象外（位置は要素ごとに決まるので「進まない」とは言えない）

### 変更しないもの（スコープ外）

- エラーの要素の既存のガード（1 個で打ち切る）
- 同梱定義の Parquet の要素数の抑え（そのままでよい）

## 受入条件

1. [x] 0 バイトで成功する要素の `repeat_count: "{2000000000}"` が、上限の数で打ち切られ、`truncated` と理由を持つこと
2. [x] 上限より少ない 0 バイトの要素の繰り返し（SQLite の NULL の列が数十個など）は、打ち切られないこと
3. [x] 0 バイトの要素と 1 バイト以上の要素が交互なら、打ち切られないこと（連続した数で数える）
4. [x] 要素ごとの seek の繰り返しは対象外であること
5. [x] 同梱定義のゴールデンが変わらないこと
6. [x] 既存テストが全て通過すること（`dotnet test` 全通過。ファズを含む）

## 影響範囲

### 変更が必要なプロジェクト

| プロジェクト | 変更内容の概要 |
|---|---|
| BinAnalyzer.Core | `DecodeOptions.MaxZeroLengthElements` |
| BinAnalyzer.Engine | `DecodeRepeatedField` の 4 つの繰り返しで、連続した 0 バイトの要素を数える（`BinaryDecoder.DefaultMaxZeroLengthElements`） |
| BinAnalyzer.Cli | 変更なし（実装メモ参照） |
| tests/BinAnalyzer.Engine.Tests | `ZeroLengthRepeatGuardTests` |

### 変更が必要なドキュメント

- [x] docs/dsl-reference.md — 「繰り返しのガード条件」
- [x] docs/cli-usage.md — 壊れた入力向けの防御の説明
- [x] docs/architecture.md — 「壊れた入力への防御」

---

## 設計メモ

### 設計方針

- 既定の上限は、正しいファイルで起きない大きさにする。SQLite の列数の上限（既定 2000、最大 32767）を超える 65536 など
- 数えるのは「連続した 0 バイトの要素」。1 バイト以上の要素で数え直す

### 代替案

- **`repeat_count` の既定の上限を残りのバイト数にする**: 0 バイトの要素が正しく並ぶ定義（virtual だけの struct の配列など）が壊れる。不採用
- **`--max-repeat` の既定値を付ける**: 正しい大きなファイル（数百万パケットの pcap）で打ち切ってしまう。不採用

---

## 実装メモ

### 実装中の設計変更

- 既存の「位置が進まないエラー要素で打ち切る」ガードの直後に、同じ条件（要素ごとの seek でない・位置が進んでいない）で連続した数を数える形にした。エラーの要素は既存のガードが 1 個で打ち切るので、数えるのは成功した 0 バイトの要素になる。エラー回復（`resync_marker`）の経路は既存の扱いのまま
- 打ち切りの理由は `65536 consecutive elements consumed 0 bytes at offset 0x…`（既存の `no progress at offset …` と同じ書き方）
- **`repeat: eof` / `repeat_until` / `repeat_while` も、今までは 0 バイトの要素で終わらなかった**（`repeat: eof` は位置が末尾に届かず、`repeat_until` / `repeat_while` は条件が変わらない限り回り続けた）。同じガードで止まる
- CLI のオプションは追加しなかった。正しいファイルで上限に達する例が無く、変える場面は API の利用者（テストなど）に限られるため。必要になれば `--max-repeat` と並べて追加する

### 追加したテスト

| テストクラス | テスト名 | 対応する受入条件 |
|---|---|---|
| ZeroLengthRepeatGuardTests | ZeroLengthElements_WithAHugeCount_AreTruncatedAtTheDefaultLimit | 1 |
| ZeroLengthRepeatGuardTests | ZeroLengthElements_InOtherRepeatModes_AreTruncated（eof・until・while） | 機能要件（全繰り返しモード） |
| ZeroLengthRepeatGuardTests | ZeroLengthElements_BelowTheLimit_AreNotTruncated | 2 |
| ZeroLengthRepeatGuardTests | AlternatingZeroLengthAndReadingElements_AreNotTruncated | 3 |
| ZeroLengthRepeatGuardTests | PerElementSeek_IsNotCounted | 4 |

