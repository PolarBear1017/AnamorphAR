# Prototype 碎片模型交接

每組各有一個 Unity 匯入包，可單獨交付。匯入後會在 `Assets/AnamorphARPrototypeFragments/` 出現對應的 Prefab、網格、材質、貼圖及 Shader。三包可一起匯入。共用的地球貼圖，以及兩個混合版本共用的 Shader，都使用相同的資產 ID。

| 匯入包 | 研究版樣式 | 碎片數 | 答案視點 |
| --- | --- | ---: | --- |
| `FadingTexture.unitypackage` | C 紋理淡出 | 450 | `EarthView` |
| `TransparentMixed.unitypackage` | 透明／圖案混合干擾（`crystal_mixed`） | 510 | `EarthView` |
| `DualViewMixed.unitypackage` | 雙視角・混合圖案干擾（`cloud_dual_mixed`） | 960 | `EarthView`、`JadeiteCabbageView` |

## 接到同學的 Unity 場景

1. 在同學的 Unity 專案選 **Assets → Import Asset Package**，選擇需要的包，保留匯入清單的所有項目。使用已啟用 **URP** 的專案。原版使用 Unity **6000.6.7f1**、URP **17.6.0**。[Unity 匯入說明](https://docs.unity.com/en-us/engine/6000.6/manual/assets-and-media/asset-packages/import)
2. 在 Project 視窗開啟 `Assets/AnamorphARPrototypeFragments/<樣式名稱>/`，把同名 Prefab 拖進場景的 Hierarchy。整組碎片一起移動、旋轉或等比例縮放。每組是一個由多片幾何組成的 Mesh，適合整組展示與旋轉。
3. 用場景既有的**透視**相機，將相機世界座標與旋轉對齊 `EarthView`。先用垂直 FOV **43.6°** 試看。地球位於模型局部 **+Z**，雙視角的翠玉白菜位於局部 **+X**，兩個視點距模型原點都是 **24.5 個局部單位**。這兩個子物件是空的 Transform，相機控制可以使用它們的世界座標和旋轉。移動、旋轉或等比例縮放 Prefab 後，使用更新後的視點位置。
4. 相機稍微移離答案視點，確認碎片因視差散開。C 的側面紋理會隨視角淡出，碎片仍不透明。兩個混合版本則會在斜視時呈現透明本體和有圖案的干擾面。

Prototype 的玩家操作、相機控制、碰撞及通關判定由場景端接上。如果要做方向判定，可以用「模型原點到相機」和「模型原點到答案視點」的向量夾角，再依關卡需求處理距離與畫面構圖。

## 這次怎麼抽出來

研究版在執行時把生成好的 Mesh、貼圖和 Shader 組成各比較樣式。交接包沿用該 Mesh 和貼圖，將三個指定樣式的材質設定存成 Unity 資產，再把每組模型和答案視點存成 Prefab、連同引用的資產一併匯出。C 的淡出改用 Prefab 局部答案座標，模型搬進其他場景並調整 Transform 後，淡出仍會對準模型自己的答案視點。

`.unitypackage` 是 Unity 的資產包，`.prefab` 是匯入後可以直接拖入場景的模型物件。若日後要交給其他 3D 軟體，可以另行匯出 FBX 網格，但觀看角度相關的 Shader 效果需要在目標軟體重建。

## 已驗證的環境

以 Unity 6000.6.7f1 和 URP 17.6.0，在獨立的驗證專案載入三包資產。將 Prefab 移動、旋轉並等比例縮放後，確認三組的地球答案視角、斜視外觀，以及雙視角的翠玉白菜視點可渲染。
