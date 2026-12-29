# 非圓形透視錯視碎片

這個 PoC 使用透明 PNG 的 Alpha 輪廓裁切 Voronoi 碎片，並沿解答相機的投影射線分散深度。預設使用 01 的圖片作示範，圖片已打包至場景。

## 觀看

開啟 `alpha_anamorphosis.blend`，按數字鍵盤 0 進入相機視角，按 Space 播放。第 1 和 160 格為解答視角，第 45、90 格為偏離視角。渲染預覽在 `aligned.png`、`transition.png` 和 `scattered.png`。

## 換圖

在 `alpha_anamorphosis.py` 頂部將 `IMAGE_PATH` 改為自己的透明 PNG 路徑，例如 `Path(r"C:\\Images\\subject.png")`。使用 Blender 的 Python 執行此腳本，會在此資料夾寫出 `alpha_anamorphosis.blend`。重建前請先備份手動修改過的同名場景。

PowerShell 範例

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --python-exit-code 1 --python "C:\AnamorphAR\Blender\03_Alpha_Anamorphosis_PoC\alpha_anamorphosis.py"
```

## 參數

- `SHARD_COUNT` 控制碎片數量。
- `MASK_GRID` 控制輪廓取樣解析度，越高越細緻，生成時間也越長。
- `ALPHA_THRESHOLD` 控制透明邊緣的保留門檻。
- `DEPTH_SCATTER` 控制深度分散，`GAP` 控制碎片間隙。
- `DECOY_TEXTURE` 開啟偏離視角的干擾紋理，`REVEAL_ANGLE` 控制紋理切換角度。
- `DISTRACTOR_COUNT` 控制額外干擾碎片數量。這些碎片在解答視角會透明。
- `FRONT_TILT` 控制碎片表面的傾斜，`STAGGER_REVEAL` 讓各片在不同角度切換紋理。
- `VIEW_FADING` 開啟依視角變化的局部隱形。各碎片使用不同的淡出相位。
- `FADE_FREQUENCY` 控制旋轉時淡入淡出的變化頻率。提高 `FADE_LOW` 會增加隱形比例，需保持低於 `FADE_HIGH`。

解答視角會保留拼合碎片的可見度。偏離時各面共用該碎片的淡出效果，包含干擾碎片。

正面在解答視角顯示原圖，偏離時顯示干擾紋理。背面與側面也有從原圖取樣的紋理。額外干擾碎片的各面同樣有紋理。

輪廓本身仍可能提示正確方向。此版本提供視角干擾紋理與透視補償，實際難度需依圖片、碎片數量及旋轉方式測試。尚未接入 Unity。
