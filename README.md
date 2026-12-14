# Rehere

1枚の写真から作った3Dシーン（[one-image-to-3d-scene](https://github.com/IWATSUKI-Masami/one-image-to-3d-scene)）を、
XRグラスで現実の部屋に実物大で表示するビューア。XREAL AURATHON（2027年1月3日締切）への応募用。

![AURA で表示した cafe-couple（デモ映像のフレーム）](docs/aura_demo.jpg)

*XREAL AURA で、写真から作った 2 人とテーブルを研究室の本棚の前に置いたところ（パネルの「● Rec」で録画。パススルーのカメラ映像と 3D の合成）。動画：[YouTube（30秒）](https://youtu.be/hkO6dlGJTVY)*

## 構成

| 場所 | 中身 |
|---|---|
| `com.iwatsuki.rehere/`（このリポジトリ） | 機種に依存しない共通パッケージ。GLBの実行時読み込み（glTFast）、床の検出と実物大配置、物体をつかむ処理、操作パネル |
| `../XrealSDK/XrealBeamSandbox` | Beam Pro + Air 2 Ultra / One Pro + Eye（XREAL SDK）。`Tools > Rehere > Build XREAL Scene` でシーンを作る |
| `../ProjectAura/AuraSandbox` | XREAL AURA（Android XR）。`Tools > Rehere > Build AURA Scene` でシーンを作る（2026-12-10 実機で動作確認） |

各プロジェクトの `Packages/manifest.json` から `file:` で参照する（XREAL版: `file:../../../Rehere/com.iwatsuki.rehere`）。

## シーンの作り方（Webアプリ側）

1. one-image-to-3d-scene で3Dシーンを作る（できれば **✨ Arrange** まで。実寸がAIの解析から決まる）
2. 3D Scene タブの **XR** ボタンで GLB を書き出す
   - メートル単位、床が y = 0、写真のカメラが原点の真上
   - 物体ごとに1ノード（`objects` の子）。各物体は約4万ポリゴンに簡略化、テクスチャはJPEG・1024px以下
   - Arrange の実寸がないときは、人物（なければ一番高い物体）の実際の高さを聞かれる

## グラスへの転送

```powershell
$adb = "C:\Program Files\Unity\Hub\Editor\6000.6.11f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe"
& $adb push scene_xr.glb /sdcard/Android/data/<パッケージ名>/files/Rehere/
```

アプリ内の「Reset」で一覧を読み直す。`*.glb` を `.bytes` に名前を変えて `Assets/Rehere/Scenes/` に置くと、APKに同梱される。

## 操作

- 物体：手（Air 2 Ultra / AURA）またはコントローラーのレイでつかんで移動・回転。両手でつかむと拡大縮小
- パネル：起動時は目の前の少し下に出て、大きく向きを変えるとついてくる。上のタイトルバーで移動、右下の角で拡大縮小（手で置いたらその場にとどまる）
  - ◀ Scene / Scene ▶（切り替え）、In front（いま見ている方向に置き直す。パネルも目の前に戻る）、Floor ▲▼（床の高さを5cmずつ補正）、Reset（読み直し）
  - ● Rec（録画の開始・停止。下の「録画」）。機種ごとのボタンは `RehereSceneSetup.Create` の `extraButtons` で足す
  - ボタンは押した瞬間に反応する（ハンドのピンチ中はレイが揺れて、通常のクリックにならないため）
- 床：平面検出がある機種は検出した床、ない機種（One Pro + Eye）は「頭の高さ − 1.55m」

## 録画（デモ映像）

パネルの **● Rec** で録画し、もう一度押すと止まる（表示は「■ Stop」）。録画の仕組みは機種ごとに違うので、各プロジェクト側に置いている。

| 機種 | 録れるもの | 仕組み | 保存先 |
|---|---|---|---|
| **AURA** | パススルーのカメラ映像＋3D（1920×1200） | Android の MediaProjection。録画のたびにシステムの確認ダイアログで「開始」を押す | `/sdcard/Movies/Rehere/` |
| **One Pro + Eye** | Eye のカメラ映像＋3D（1920×1080） | XREAL SDK のキャプチャ | `Movies/Rehere` とアプリのフォルダ |
| Air 2 Ultra | 3D だけ（グリーンバック。別に撮った部屋の映像とクロマキー合成する） | XREAL SDK のキャプチャ | 同上 |

- AURA はアプリのボタンのほかに、クイック設定の「スクリーン レコーダー」や `adb shell screenrecord` でも同じ合成映像が録れる
- パネルや手・コントローラーのレイも映る。音声は録らない
- PC への取り出し: `adb pull /sdcard/Movies/Rehere/<ファイル名> .`
- デモ映像（2026-12-14、AURA、30 秒、1920×1200）: [YouTube](https://youtu.be/hkO6dlGJTVY)。元のファイルは `recordings/aura_demo_Rehere_20261214_142209.mp4`。
  シーンは cafe-couple。パネルを脇へ寄せ、部屋を見回してから近づいてテーブルのカップをのぞき込む。
  動画は大きいので git には入れていない（`recordings/` は `.git/info/exclude` で除外。README の画像はそのフレーム）
- 詳しくは [AuraSandbox](https://github.com/IWATSUKI-Masami/AuraSandbox#録画デモ映像) と [XrealBeamSandbox](https://github.com/IWATSUKI-Masami/XrealBeamSandbox#録画デモ映像) の README

## テスト

```bash
unity test <project-path> --mode EditMode   # Editor を閉じた状態で。manifest の testables に com.iwatsuki.rehere が必要
```
