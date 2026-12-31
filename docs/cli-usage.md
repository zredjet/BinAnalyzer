# CLIリファレンス

## 基本コマンド

```
binanalyzer [<file>] -f <format> [-o <output>] [--color <mode>] [--no-validate] [--on-error <mode>] [--max-repeat <N>] [--filter <pattern>...] [--stdin] [-q] [--error-format <format>]
```

### 引数

| 引数 | 説明 |
|------|------|
| `file` | 解析対象のバイナリファイル（`-` でstdin入力、省略時は `--stdin` が必要） |

### オプション

| オプション | 説明 | デフォルト |
|------------|------|-----------|
| `-f, --format <file>` | フォーマット定義ファイル（`.bdef.yaml`）**必須** | — |
| `-o, --output <format>` | 出力形式（`tree`, `json`, `hexdump`, `html`, `map`, `csv`, `tsv`, `tui`, `gui`） | `tree` |
| `--color <mode>` | カラー出力（`auto`, `always`, `never`） | `auto` |
| `--no-validate` | フォーマット定義のバリデーションをスキップ | — |
| `--on-error <mode>` | エラー時の動作（`stop`, `continue`） | `stop` |
| `--filter <pattern>` | 出力フィルタ（フィールドパスパターン、複数指定可） | — |
| `--stdin` | 標準入力からバイナリデータを読み込む | — |
| `-q, --quiet` | デコード結果を出力せず、終了コードのみ返す（バリデーション用途） | — |
| `--max-repeat <N>` | 繰り返し回数のグローバル上限（フォーマット定義の `repeat_max` が優先） | — |
| `--error-format <format>` | エラー出力形式（`text`, `json`） | `text` |

### 終了コード

| コード | 意味 |
|--------|------|
| `0` | 正常終了 |
| `1` | エラー（ファイル未検出、フォーマット定義エラー、デコードエラー等） |
| `2` | バリデーション失敗（デコード成功だが `validate` 式が false） |

### エラー回復

`--on-error` オプションでデコードエラー時の動作を制御します:

| モード | 動作 |
|--------|------|
| `stop` | エラー発生時に解析を中断する（デフォルト） |
| `continue` | エラー箇所をスキップして解析を継続する |

`continue` モードではエラー箇所が `DecodedError` ノードとしてツリーに含まれ、赤色で表示されます。全エラーのサマリーが解析後にstderrに出力されます。

```bash
# エラーを無視して解析を継続
dotnet run --project src/BinAnalyzer.Cli -- broken.bin -f formats/png.bdef.yaml --on-error continue
```

### 繰り返しガード

`--max-repeat` オプションで全繰り返しフィールドにグローバルな上限を設定できます。壊れたバイナリで巨大な繰り返しカウントが検出された場合のメモリ枯渇やハングを防止します。

フォーマット定義のフィールドレベルで `repeat_max` が指定されている場合、そちらが優先されます。

検証の診断には定義元の位置が付きます（例: `エラー [VAL002]: ... (isobmff.bdef.yaml:9)`。インポートされた struct はインポート先のファイル名と行）。JSON 形式（`--error-format json`、`validate --format json`）では `file` / `line` として出ます。

このほかエンジンには壊れた入力向けの固定の防御があります（REQ-160）: struct / switch の入れ子は 64 段で打ち切り（API では `DecodeOptions.MaxDepth` で変更可）、サイズ・オフセット式が 0〜2^31-1 の範囲外ならデコードエラー、エラー継続モードで位置が進まない要素は繰り返しを打ち切ります。0 バイトで成功する要素が 65536 個続いた繰り返しも打ち切ります（REQ-197。API では `DecodeOptions.MaxZeroLengthElements` で変更可）。

```bash
# 繰り返しを最大1000要素に制限
dotnet run --project src/BinAnalyzer.Cli -- broken.bin -f formats/png.bdef.yaml --max-repeat 1000

# エラー回復と併用
dotnet run --project src/BinAnalyzer.Cli -- broken.bin -f formats/png.bdef.yaml --on-error continue --max-repeat 500
```

ガードにより打ち切られた配列はツリー出力で `(truncated: ...)` と表示され、JSON出力では `truncated: true` と `truncation_reason` フィールドが追加されます。

### バリデーション

デフォルトではデコード前にフォーマット定義の静的検証が実行されます。エラーが検出された場合、解析は中断されます。警告はstderrに表示されますが解析は継続します。

`--no-validate` を指定するとバリデーションをスキップします。

検証項目:
- 未定義のstruct/enum/flags参照
- switch型フィールドの必須プロパティ
- サイズ指定が必要な型のサイズ未指定
- alignの値が正の整数であること
- virtual型フィールドのvalue未指定
- seek_restoreがseekなしで指定されている
- string_tableが整数型以外に指定されている（警告）
- 未使用のenum/flags/struct定義（警告）

検証コード（`VAL001` 等）の全件と重大度は [parser-design.md](parser-design.md) の「FormatValidator の検証」節を参照してください。

## 出力形式

### tree（デフォルト）

構造をインデント付きツリーで表示します。フィールド名、オフセット、サイズ、値を階層的に表示します。

```bash
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml
```

```
PNG [0x00000000] (45 bytes)
├── signature [0x00000000] (8 bytes): 89 50 4E 47 0D 0A 1A 0A  ✓
└── chunks [0x00000008] (37 bytes) [2 items]
    ├── #0 → chunk [0x00000008] (25 bytes)
    │   ├── length: 13
    │   ├── type: "IHDR"
    │   └── ...
    └── #1 → chunk [0x00000021] (12 bytes)
        └── ...
```

### json

デコード結果をJSON形式で出力します。プログラムからの後処理に適しています。

```bash
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml -o json
```

各ノードは `_type`（ノード種別: `integer` / `string` / `struct` / `array` …）と `type`（フォーマット定義の `type:` の正規名: `uint32` / `ascii` / `switch` …。ルートには無い）を持ちます。

### hexdump

フィールド注釈付きのヘックスダンプを出力します。各バイト範囲がどのフィールドに属するかを確認できます。

```bash
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml -o hexdump
```

### html

インタラクティブなHTMLレポートを生成します。ブラウザで開いて折りたたみ/展開操作が可能です。ダークテーマに対応しています。

検索機能も内蔵しています:
- 画面上部の検索バーでフィールド名・値・enumラベル等をインクリメンタル検索
- マッチしたノードはハイライト表示され、自動的に折りたたみが展開されます
- キーボードショートカット: `/`（検索フォーカス）、`Enter`（次へ）、`Shift+Enter`（前へ）、`Escape`（クリア）

```bash
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml -o html > report.html
```

### map

バイナリのフィールドレイアウトをバーチャート形式でビジュアル表示します。各フィールドが占めるバイト範囲を直感的に確認できます。

```bash
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml -o map
```

### csv

デコード結果をCSV形式で出力します。カラムは `path,type,offset,size,value,validation` です。リーフフィールドのみ出力します（構造体・配列ノードは行を出力しません）。RFC 4180準拠のエスケープに対応しています。

```bash
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml -o csv
```

### tsv

CSV と同じ構造でタブ区切りの出力です。

```bash
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml -o tsv
```

### gui

デスクトップ GUI（Photino.Blazor）を起動します。ヘックスビュー・構造ツリー・インスペクター・構造マップがホバー／選択で連動し、右ペインでフォーマット定義（YAML）と 2 ファイルの構造差分を切り替えて表示できます。同じ画面は Web 版（`src/BinAnalyzer.Web`）でも利用できます。

```bash
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml -o gui
```

#### レイアウト

- **タイトルバー** — 開いているファイルのタブ（未保存なら `●`）。`+` で別のファイルを開く。右側に Undo / Redo / 保存 / 名前を付けて保存
- **コマンドバー** — フォーマット定義の切り替え（拡張子で自動検出）、エンディアンの上書き（既定 / BE / LE）、ライブデコード、差分、フィールド検索（`Ctrl+K`、`**.width` のようなパスパターンも可）
- **ヘックスビュー** — フィールド種別ごとに色分け（マジック / 長さ / タグ / 数値 / 文字列 / CRC / 圧縮 / パディング）。行末に「この行で決まる値」を注釈表示
- **右ペイン: 構造** — ツリー＋インスペクター（型・位置・生バイト・値・enum・フラグ・検証）。値は編集できる（下記）
- **右ペイン: 定義** — フォーマット定義 YAML。選択フィールドの定義行をハイライト
- **右ペイン: 差分** — 別タブ（または別ファイル）との構造差分。行クリックで該当フィールドを選択
- **フッター** — 構造マップ（バイト数に比例した幅）とステータスバー

#### 値の編集・書き戻し

インスペクターの「値」欄でフィールドを書き換えられます（構造を見ながら編集するバイナリエディタ）。

- 対象: 整数（10 進または `0x` 16 進）、浮動小数点、固定長文字列、固定長バイト列（`89 50 4E 47` 形式の 16 進）。enum 参照付き整数は選択肢から選ぶ
- 入力中に「書き込み」欄へ実際に書かれるバイト列（エンディアン・サイズ反映）を表示。範囲外（`uint8` に 300 等）や桁数不足はエラーになり適用できない
- 「再計算」欄に、変更範囲を算出対象に含むチェックサム（`checksum:` 定義）を事前表示。**適用**すると本体と一緒に再計算して書き戻す（例: PNG の IHDR `width` を変えると同じチャンクの `crc` が更新され、検証は ✓ のまま）
- **適用**（Enter）でメモリ上のデータを書き換えて再デコードし、ヘックス・ツリー・構造マップ・ステータスが更新される。**元に戻す**は読み込み時のバイト列に戻す。Esc で入力を破棄
- Undo / Redo: タイトルバー右側のボタンまたは `Ctrl+Z` / `Ctrl+Y`（`Ctrl+Shift+Z`）
- 保存: タイトルバー右側の **保存**（`Ctrl+S`）は元のファイルに上書き、**名前を付けて保存**はネイティブダイアログ。Web 版はダウンロードになる。未保存の変更があるタブには `●` が付く
- 編集できないもの: 可変長整数（LEB128 / VLQ）、NUL 終端文字列、ビットストリームのフィールド、圧縮ストリーム内のフィールド、struct / array 自体（子を個別に編集する）。サイズが変わる編集（配列要素の追加削除など）は未対応
- 長さ・個数を決めるフィールドを変えると後続のオフセットが再デコードで動く旨を警告表示する

#### 動作環境

- Windows: WebView2 ランタイム（Windows 11 は標準搭載。Windows 10 は [Evergreen ランタイム](https://developer.microsoft.com/microsoft-edge/webview2/) を導入）
- macOS: WKWebView（標準搭載）
- Linux: WebKitGTK 4.1 系が必要（Debian / Ubuntu: `sudo apt install libwebkit2gtk-4.1-0 libgtk-3-0 libnotify4`、Fedora: `sudo dnf install webkit2gtk4.1 gtk3 libnotify`）。X11 / Wayland のディスプレイも必要

必要なランタイムが無い場合は起動せず、導入方法を標準エラーに出して終了コード 1 で戻ります。

#### 大きなファイル

ヘックスビューとツリーは見えている行だけを描画するので、数十 MB のファイルでも開いた後の操作は軽いままです（50 MB / 120 万ノードの PCAP で、開いてから最初の描画まで約 2.7 秒、選択の反映は約 40 ms。`docs/benchmark-baseline.md` を参照）。
ただしデコード結果はノードごとにオブジェクトを持つため、メモリはファイルの十数倍（小さなパケットが並ぶ PCAP では数百倍）になります。デスクトップ版は 256 MB を超えるファイルを開く前に確認を出します。閾値は `BINANALYZER_GUI_LARGE_FILE_MB` で変更できます（`0` で確認しない）。Web 版は 100 MB が上限です。

#### テスト・CI 向け環境変数

| 変数 | 意味 |
|---|---|
| `BINANALYZER_GUI_AUTOCLOSE` | ウィンドウが開いてから自動で閉じるまでのミリ秒。`1` / `true` は既定の 3000 ms。CI の起動スモーク用 |
| `BINANALYZER_GUI_DEBUG` | `1` で埋め込み資産の配信ログと Photino の詳細ログを標準エラーに出す |
| `BINANALYZER_GUI_LARGE_FILE_MB` | 開く前に確認するファイルサイズの閾値（MB）。既定 256、`0` で確認しない |
| `BINANALYZER_GUI_TIMING` | `1` で「開く」の各段階（デコード / 索引 / 構造マップ / 集計）、最初の描画、選択の反映までの時間を標準エラーに出す |
| `BINANALYZER_GUI_TIMING_SELECT` | ノード ID。最初の描画から 3 秒後にそのノードを選択し、反映までの時間を計測する（`BINANALYZER_GUI_TIMING=1` と併用） |

フォーマット定義は、実行ファイルの隣またはカレントディレクトリの `formats/` と、`-f` で指定したファイルから選択できます。

### tui

対話型ターミナルUI（TUI）を起動します。Terminal.Gui v2 ベースの3ペイン構成で、デコード結果を対話的に探索できます。

```bash
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml -o tui
```

#### レイアウト

- **左上: Tree** — デコード結果のツリービュー。ノードの展開・折りたたみが可能
- **右上: Detail** — 選択ノードの詳細情報（型、オフセット、サイズ、値など）
- **下段: Hex** — 選択ノードに対応するバイト範囲のヘックスダンプ（`^^` マーカーでハイライト）

#### キーバインド

| キー | 動作 |
|------|------|
| `↑` / `↓` | ツリーノード間移動 |
| `→` / `Enter` | ノード展開 |
| `←` | ノード折りたたみ |
| `Tab` | ペイン間移動 |
| `e` | 全ノード展開 |
| `c` | 全ノード折りたたみ |
| `/` | 検索バーを表示 |
| `n` | 次の検索結果へジャンプ |
| `N`（Shift+n） | 前の検索結果へジャンプ |
| `Escape` | 検索バーを閉じる |
| `q` | TUI終了 |

## 出力フィルタ

`--filter` オプションでフィールドパスパターンを指定して、出力を絞り込むことができます。

### パスパターン

- パス区切りは `.`（ドット）
- `*` は任意の1階層にマッチ
- `**` は任意の0階層以上にマッチ
- 複数指定はOR結合（`--filter "a.b" --filter "c.d"`）

### パスパターンの例

| パターン | マッチ対象 |
|----------|-----------|
| `chunks.*.type` | 全チャンクのtypeフィールド |
| `**.width` | 任意の深さのwidthフィールド |
| `chunks.0.data` | 最初のチャンクのdata |
| `header.*` | header直下の全フィールド |

### 使用例

```bash
# 全チャンクのtype名だけを一覧
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml --filter "PNG.chunks.*.type"

# CSV出力と組み合わせてデータ抽出
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml -o csv --filter "**.width" --filter "**.height"
```

## diff サブコマンド

2つのバイナリファイルを同じフォーマット定義で解析し、構造的な差分を表示します。

```
binanalyzer diff <file1|dir1> <file2|dir2> -f <format> [--output <format>] [--color <mode>] [--summary] [--summary-only] [--only-diff]
```

### 引数

| 引数 | 説明 |
|------|------|
| `file1` / `dir1` | 比較元のバイナリファイルまたはディレクトリ |
| `file2` / `dir2` | 比較先のバイナリファイルまたはディレクトリ |

両方にディレクトリを指定するとバッチモードになります。ファイルとディレクトリの混在指定はエラーになります。

### オプション

| オプション | 説明 | デフォルト |
|------------|------|-----------|
| `-f, --format <file>` | フォーマット定義ファイル（`.bdef.yaml`）**必須** | — |
| `--output <format>` | 出力形式（`flat`, `tree`, `hexdump`） | `flat` |
| `--color <mode>` | カラー出力（`auto`, `always`, `never`） | `auto` |
| `--summary` | 詳細差分の末尾に統計サマリー（Changed/Added/Removed件数、一致率）を追加表示 | — |
| `--summary-only` | 統計サマリーのみ表示（詳細差分を省略） | — |
| `--only-diff` | `--output hexdump` で差分のある行だけを表示（飛ばした行は `...`） | — |

### 出力形式

| 形式 | 説明 |
|------|------|
| `flat` | 差分フィールドのパスと値の一覧をフラットに表示（デフォルト） |
| `tree` | デコード済みツリー構造で差分を表示。同一ノードは `(同一)` と表示し、変更箇所をハイライト |
| `hexdump` | バイト単位の差分を hexdump 形式で表示（同じオフセット同士を比較）。差分のある行は `-`（file1）/ `+`（file2）の 2 行で、差分バイトを赤 / 緑で強調（色が無効なときは `^^` の行を添える）。行の右端にその行の最初の差分バイトが属するフィールドのパス。長さが違う場合、短い側の末尾を越えるバイトは差分として扱う。デコードに失敗しても続ける（フィールド名にだけ使う） |

`hexdump` の出力例（`--only-diff --color never`）:

```
  Offset    00 01 02 03 04 05 06 07  08 09 0A 0B 0C 0D 0E 0F  ASCII             Field
  ────────  ─────────────────────────────────────────────────  ────────────────  ─────────────────────
  ...
- 00000010  00 00 00 01 00 00 00 01  08 02 00 00 00 90 77 53  ..............wS  chunks[0].data.width
+ 00000010  00 00 00 02 00 00 00 01  10 02 00 00 00 90 77 53  ..............wS
                     ^^              ^^
  ...

差分: 2 バイト（1 行）  file1 45 バイト / file2 45 バイト
```

### 終了コード

| コード | 意味 |
|--------|------|
| `0` | 差分なし |
| `1` | 差分あり、またはエラー |

### 使用例

```bash
# フラット形式（デフォルト）
dotnet run --project src/BinAnalyzer.Cli -- diff original.png modified.png -f formats/png.bdef.yaml

# バイト単位の差分（差分のある行だけ）
dotnet run --project src/BinAnalyzer.Cli -- diff original.png modified.png -f formats/png.bdef.yaml --output hexdump --only-diff

# ツリー形式
dotnet run --project src/BinAnalyzer.Cli -- diff original.png modified.png -f formats/png.bdef.yaml --output tree

# 詳細差分 + 統計サマリー
dotnet run --project src/BinAnalyzer.Cli -- diff original.png modified.png -f formats/png.bdef.yaml --summary

# 統計サマリーのみ（詳細省略）
dotnet run --project src/BinAnalyzer.Cli -- diff original.png modified.png -f formats/png.bdef.yaml --summary-only
```

### バッチモード（ディレクトリ指定）

2つのディレクトリを指定すると、同名ファイル同士を自動的にペアリングして一括比較します。

```bash
# ディレクトリ内の全ファイルを一括比較
dotnet run --project src/BinAnalyzer.Cli -- diff dir_v1/ dir_v2/ -f formats/png.bdef.yaml
```

バッチモードではファイルごとの比較結果がサマリーレポートとして出力されます:

```
--- バッチdiffレポート ---

ファイル比較結果:

  ファイル名                         結果     変更  追加  削除
  ----------------------------------------------------------------------
  file1.bin                          同一
  file2.bin                          差分あり     3     1     0
  file3.bin                          エラー   decode failed

左ディレクトリのみ (1 件):
  - file4.bin

右ディレクトリのみ (1 件):
  + file5.bin

合計: 3 ファイル比較, 1 同一, 1 差分あり, 1 エラー
```

バッチモード固有の動作:

- `--output`, `--summary`, `--summary-only` オプションは無視されます（バッチレポートが常に出力）
- ファイルペアリングはファイル名で突合（非再帰、サブディレクトリは対象外）
- 各ファイルのデコードエラーは個別にキャッチされ、バッチ全体は中断しません
- 終了コード: `0` = 全ファイル同一、`1` = 差分あり・エラーあり・片方のみのファイルあり

## カラー出力

`--color` オプションで制御します:

| モード | 動作 |
|--------|------|
| `auto` | 端末出力時のみカラー表示。リダイレクト・パイプ時は無効 |
| `always` | 常にANSIカラーを使用 |
| `never` | カラーを使用しない |

### カラースキーム

tree出力でのカラー割り当て:

| 色 | 用途 |
|----|------|
| シアン | フィールド名、数値 |
| 緑 | 文字列値、バリデーション成功（✓） |
| 黄 | ヘックスバイト列 |
| マゼンタ | enumラベル |
| 赤 | バリデーション失敗（✗） |
| 暗色 | オフセット、サイズ、ツリー罫線 |

## schema サブコマンド

フォーマット定義（IR）から struct 間の参照関係を Mermaid または Graphviz DOT 形式で出力します。バイナリファイルは不要です。

```
binanalyzer schema <format-file> [-o <output>]
```

### 引数

| 引数 | 説明 |
|------|------|
| `format-file` | フォーマット定義ファイル（`.bdef.yaml`） |

### オプション

| オプション | 説明 | デフォルト |
|------------|------|-----------|
| `-o, --output <format>` | 出力形式（`mermaid`, `dot`, `graphviz`） | `mermaid` |

### 出力形式

| 形式 | 説明 |
|------|------|
| `mermaid` | Mermaid classDiagram 形式（デフォルト）。GitHub Markdown に直接埋め込み可能 |
| `dot` / `graphviz` | Graphviz DOT digraph 形式。`dot` コマンドで SVG/PNG に変換可能 |

### 出力内容

- 各 struct が Mermaid ではクラス、DOT ではレコードノードとして表示
- ルート struct はステレオタイプ（`<<root>>`）または太枠で強調
- struct フィールド参照、switch 分岐、圧縮フィールドがエッジとして表示
- 繰り返しフィールドは `*` 多重度付き

### 使用例

```bash
# Mermaid形式でスキーマ図を出力（デフォルト）
dotnet run --project src/BinAnalyzer.Cli -- schema formats/png.bdef.yaml

# Graphviz DOT形式で出力
dotnet run --project src/BinAnalyzer.Cli -- schema formats/otf.bdef.yaml -o dot

# DOT出力をSVGに変換（Graphvizが必要）
dotnet run --project src/BinAnalyzer.Cli -- schema formats/png.bdef.yaml -o dot | dot -Tsvg -o schema.svg
```

## validate サブコマンド

フォーマット定義ファイルの静的検証を実行します。バイナリファイルは不要です。

```
binanalyzer validate <files...> [--format <format>] [--warnings-as-errors]
```

### 引数

| 引数 | 説明 |
|------|------|
| `files` | 検証対象のフォーマット定義ファイル（1つ以上） |

### オプション

| オプション | 説明 | デフォルト |
|---|---|---|
| `--format <format>` | 出力形式（`text`, `json`） | `text` |
| `--warnings-as-errors` | 警告をエラーとして扱う | — |

### 終了コード

| コード | 意味 |
|---|---|
| `0` | エラーなし（警告のみ or 問題なし） |
| `1` | エラーあり（1つ以上のファイルでバリデーションエラー検出） |

`--warnings-as-errors` 指定時は警告もエラー扱いとなり、警告のみの場合も終了コード1。DSL に無いキー（書き間違い）は警告 VAL123 になるので、定義を CI で検査するときは `--warnings-as-errors` を付けると確実です。

### 使用例

```bash
# 単一ファイル検証
dotnet run --project src/BinAnalyzer.Cli -- validate formats/png.bdef.yaml

# 複数ファイル検証
dotnet run --project src/BinAnalyzer.Cli -- validate formats/png.bdef.yaml formats/zip.bdef.yaml formats/elf.bdef.yaml

# JSON出力
dotnet run --project src/BinAnalyzer.Cli -- validate formats/png.bdef.yaml --format json

# エラーのみ表示（警告抑制）
dotnet run --project src/BinAnalyzer.Cli -- validate formats/png.bdef.yaml --warnings-as-errors
```

## patch サブコマンド

フォーマット定義に基づいてフィールドの値を書き換え、別ファイルに出力します（構造認識型のバイナリ編集）。GUI の値編集（`-o gui`）と同じエンコーダとチェックサム再計算を使います。

```
binanalyzer patch <file> -f <format> --set <path>=<value> [--set ...] -o <output> [--dry-run] [--no-checksum]
```

### 引数

| 引数 | 説明 |
|------|------|
| `file` | 書き換え対象のバイナリファイル（`-` で stdin）。このファイル自体は変更しない |

### オプション

| オプション | 説明 | デフォルト |
|---|---|---|
| `-f, --format <format>` | フォーマット定義ファイル（必須） | — |
| `-s, --set <path>=<value>` | 書き換えるフィールドと値。複数指定可 | — |
| `-o, --output <output>` | 出力ファイル。入力と同じパスはエラー。`--dry-run` 時は省略可 | — |
| `--dry-run` | 変更内容（値・バイト列・再計算されるチェックサム）を表示するだけでファイルを作成しない | — |
| `--no-checksum` | 変更範囲を含むチェックサム（`checksum:` 定義）を再計算しない | — |
| `--no-validate` | フォーマット定義のバリデーションをスキップ | — |
| `--error-format <text\|json>` | エラー出力形式 | `text` |

### フィールドパスと値

- パスは出力フィルタや GUI の検索と同じ記法: struct は `.`、配列要素は `[i]`（例: `chunks[0].data.width`）。見つからない場合は末尾の名前が一致する候補を示す
- 整数: 10 進または `0x` 16 進（`--set 'chunks[0].data.width=0x10'`）。型の範囲外（`uint8` に 300 等）はエラー
- enum 参照付き整数: 数値のほかラベルも可（`--set 'chunks[0].data.color_type=truecolor_alpha'`）
- 浮動小数点: `1.5` など（`float16` / `float32` / `float64`）。型の範囲外（`float16` に 70000 等）はエラー。精度に合わせて丸める
- 固定長文字列: エンコード後のバイト数がフィールドサイズ以下であること。不足分は `0x00` で埋める
- バイト列: 16 進（`--set 'signature=89 50 4E 47 0D 0A 1A 0A'`）。サイズはフィールドと同じであること
- 書き換えできないもの: 可変長整数（LEB128 / VLQ）、NUL 終端文字列、ビットストリームのフィールド、圧縮ストリーム内のフィールド、struct / array 自体
- 複数の `--set` は全て元ファイルのレイアウトで解決する。長さ・個数を決めるフィールドを変える場合は注意が表示される
- シェルでは `[` `]` がグロブ展開されるので、パスはクォートする

### 終了コード

| コード | 意味 |
|---|---|
| `0` | 成功（`--dry-run` 含む）。書き換え後のデコードにエラーやチェックサム不一致が残る場合は標準エラーに警告 |
| `1` | 引数エラー、フィールドが見つからない、値が不正、書き換え不可のフィールド、入出力エラー |

### 使用例

```bash
# IHDR の width を 2 に。同じチャンクの crc は自動で再計算される
dotnet run --project src/BinAnalyzer.Cli -- patch image.png -f formats/png.bdef.yaml --set 'chunks[0].data.width=2' -o patched.png

# 変更内容の確認だけ（ファイルは作らない）
dotnet run --project src/BinAnalyzer.Cli -- patch image.png -f formats/png.bdef.yaml --set 'chunks[0].data.width=2' --dry-run

# 複数フィールド、enum はラベル指定
dotnet run --project src/BinAnalyzer.Cli -- patch image.png -f formats/png.bdef.yaml \
  --set 'chunks[0].data.width=2' --set 'chunks[0].data.color_type=truecolor_alpha' -o patched.png

# チェックサムを意図的に壊したまま出力する（検証テスト用）
dotnet run --project src/BinAnalyzer.Cli -- patch image.png -f formats/png.bdef.yaml --set 'chunks[0].data.width=2' -o broken.png --no-checksum
```

`--dry-run` の出力例:

```
[dry-run] chunks[0].data.width (u32) @0x00000010 4 B
  値:     1 → 2
  バイト: 00 00 00 01 → 00 00 00 02
[dry-run] チェックサム再計算: 1 件
  chunks[0].crc (CRC-32) @0x0000001D: 90 77 53 DE → 7B 40 E8 DD
[dry-run] ファイルは作成しません
```

## パイプライン統合

CLIはパイプラインやCI/CDスクリプトでの利用を想定した機能を備えています。

### stdin入力

`-`（ハイフン）または `--stdin` オプションで標準入力からバイナリデータを読み込めます。

```bash
# ネットワーク取得と組み合わせ
curl -s https://example.com/file.png | binanalyzer - -f formats/png.bdef.yaml

# --stdin オプション
curl -s https://example.com/file.png | binanalyzer --stdin -f formats/png.bdef.yaml

# dd で切り出したデータを解析
dd if=disk.img bs=512 count=1 2>/dev/null | binanalyzer - -f formats/mbr.yaml
```

### バリデーション専用モード（`--quiet`）

`--quiet` / `-q` オプションを指定すると、stdoutへのデコード結果出力を抑制し、終了コードのみを返します。CI/CDでのバイナリ構造検証に適しています。

```bash
# バリデーションのみ実行（結果は終了コードで判定）
binanalyzer image.png -f formats/png.bdef.yaml --quiet
echo $?  # 0=成功, 1=エラー, 2=validate式失敗
```

`--quiet` でもstderrへの警告・エラー出力は行われます。

### JSON形式エラー出力

`--error-format json` を指定すると、stderrへのエラー出力がJSON形式になります。

```bash
# エラーをJSON形式で取得
binanalyzer broken.bin -f formats/png.bdef.yaml --error-format json 2>errors.json
```

JSON出力例:

```json
{"type":"error","message":"ファイルが見つかりません: broken.bin"}
```

```json
{"type":"decode_error","message":"...","offset":123,"offset_hex":"0x0000007B","field_path":"header.magic","field_type":"bytes","hint":"..."}
```

```json
{"type":"validation","errors":[{"code":"VAL001","message":"...","struct":"header","field":"magic"}],"warnings":[]}
```

### パイプ切断ハンドリング

stdout がパイプで接続されている場合、受信側が閉じた（broken pipe）際にクラッシュせず正常終了（exit 0）します。

```bash
# head で最初の1行だけ取得してもクラッシュしない
binanalyzer image.png -f formats/png.bdef.yaml -o json | head -1
```

## 使用例

```bash
# PNGファイルをツリー表示
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml

# JSON形式で出力
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml -o json

# ヘックスダンプ表示
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml -o hexdump

# HTMLレポート生成
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml -o html > report.html

# ビジュアルマップ表示
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml -o map

# CSV形式で出力
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml -o csv

# TSV形式で出力
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml -o tsv

# カラー出力を強制
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml --color always

# 2つのファイルの差分比較（フラット形式）
dotnet run --project src/BinAnalyzer.Cli -- diff v1.png v2.png -f formats/png.bdef.yaml

# 2つのファイルの差分比較（ツリー形式）
dotnet run --project src/BinAnalyzer.Cli -- diff v1.png v2.png -f formats/png.bdef.yaml --output tree

# 差分比較に統計サマリーを追加表示
dotnet run --project src/BinAnalyzer.Cli -- diff v1.png v2.png -f formats/png.bdef.yaml --summary

# 統計サマリーのみ表示（詳細差分を省略）
dotnet run --project src/BinAnalyzer.Cli -- diff v1.png v2.png -f formats/png.bdef.yaml --summary-only

# バリデーションをスキップして解析
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml --no-validate

# エラーを無視して解析を継続
dotnet run --project src/BinAnalyzer.Cli -- broken.bin -f formats/png.bdef.yaml --on-error continue

# 出力フィルタで特定フィールドのみ表示
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml --filter "PNG.chunks.*.type"

# フィルタとCSVを組み合わせてデータ抽出
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml -o csv --filter "**.width" --filter "**.height"

# フォーマット定義のスキーマ図をMermaid形式で出力
dotnet run --project src/BinAnalyzer.Cli -- schema formats/png.bdef.yaml

# スキーマ図をGraphviz DOT形式で出力
dotnet run --project src/BinAnalyzer.Cli -- schema formats/otf.bdef.yaml -o dot

# 対話型TUIで探索
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml -o tui

# stdin からデコード（ - 指定）
cat image.png | dotnet run --project src/BinAnalyzer.Cli -- - -f formats/png.bdef.yaml

# stdin からデコード（--stdin オプション）
cat image.png | dotnet run --project src/BinAnalyzer.Cli -- --stdin -f formats/png.bdef.yaml

# バリデーションのみ（quiet モード）
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml --quiet; echo $?

# JSON出力をパイプで後処理
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml -o json | jq '.header'

# エラーをJSON形式で出力
dotnet run --project src/BinAnalyzer.Cli -- image.png -f formats/png.bdef.yaml --error-format json 2>errors.json
```
