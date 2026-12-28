# 沉夢行者

第一人稱 3D 夢境遊戲，用 Unity 開發，還在製作中。

你被舊日支配者詛咒，每晚都被拖進祂的夢。你手上只有闇柱：在牆上丟兩個錨點，柱子會從一端慢慢長向另一端，把擋在中間的東西推過去、碾碎。長好的柱子會永遠留下，改變整個夢的地形。

設計：YoyoCc，程式協力：Claude

## 目前進度

- 走動、視角和闇柱：完成，已在 Unity 裡跑過
- 闇柱第 6 版外觀：寫好了，還沒在 Unity 裡測試
- 敵人和理智系統：設計中，還沒做

## 這裡有什麼

| 資料夾 | 內容 |
|---|---|
| `Assets/Scripts/` | 遊戲腳本（C#） |
| `Assets/DarkPillarV6/` | 闇柱第 6 版外觀：Shader、腳本和墨舌貼圖 |
| `art/dark-pillar-v5/` | 闇柱第 5 版模型（Blender 原始檔和 FBX） |
| `prototypes/twist-greybox/` | 早期的「扭曲」手感試作，用瀏覽器打開 |
| `prototypes/dark-pillar-v6-web/` | 闇柱第 6 版外觀的網頁預覽 |

這裡只有腳本和美術檔，不是完整的 Unity 專案，沒有場景和專案設定。

## 怎麼在 Unity 裡打開

1. 用 Unity 6 建一個新的 Universal 3D 專案。
2. 把 `Assets/Scripts` 放進專案的 `Assets` 資料夾。
3. 在上方選單選「沉夢行者 > 建立灰盒房間和玩家」，再按播放。

操作：WASD 移動，Shift 跑，空白鍵跳，左鍵丟錨點，右鍵收回，E 發動闇柱。

## 怎麼看網頁試作

在這個資料夾執行 `python3 -m http.server 8000`，再打開 http://localhost:8000/prototypes/twist-greybox/ 或 http://localhost:8000/prototypes/dark-pillar-v6-web/ 。闇柱預覽需要網路（從 jsDelivr 載入 three.js，MIT 授權）。
