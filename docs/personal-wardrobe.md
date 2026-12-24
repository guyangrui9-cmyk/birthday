# 两个人的衣橱

进入游戏时默认控制「我」。按 Tab 切换到另一人，也可以点击对方。两个人的位置和朝向分别保留。客厅和电竞房之间切换时，两人一起过门。

用 WASD 或方向键走路，按 E 互动。按 C 或点客厅的衣柜打开衣橱。通过「我的衣橱」和「刘瑶的衣橱」分别换装，选衣服时不改变当前控制的角色。批量管理只影响当前衣橱。

Windows 沿用刘瑶的 `%LOCALAPPDATA%\BirthdayRoom\wardrobe.txt`，新增角色使用同目录下的 `my-wardrobe.txt`。macOS 分别使用 `wardrobe` 和 `my-wardrobe` 两个本地存储键。

## 角色素材

[六套造型的三视图](../图像素材/人物/我的衣橱/三视图.png)依次为奶黄夹克、反戴棒球帽、白色风衣、橘色远足、湖边黑 T 和星星主厨。生成图集时，第 4 套单独使用[新版橘色远足三视图](../图像素材/人物/我的衣橱/橘色远足-三视图.png)，与米白 T 恤和牛仔裤的画风一致。游戏只读取[行走图集](../图像素材/人物/我的衣橱/行走)。重新生成图集不需要私人照片和视频。

每张图集有 3 行 33 列，单格 112 × 200，脚底对齐第 196 行。三行分别为正面、右侧面、背面，向左时镜像显示。第一列是站立姿势，后面是完整步幅和半步幅各 16 帧。侧面袖子轮廓、衣摆、底色和摆幅按服装分别设置。若重绘三视图，需要一起校对这些位置。

## 重新生成与检查

在项目根目录的 PowerShell 中使用 .NET Framework 编译器。下列命令会从三视图重建六张行走图集。

```powershell
$csc = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$library = (Resolve-Path '图像素材/人物/我的衣橱').Path
New-Item -ItemType Directory -Force -Path 'work' | Out-Null
& $csc /nologo /codepage:65001 /reference:System.Drawing.dll "/out:$pwd\work\PrepareMine.exe" (Resolve-Path '代码/tools/PrepareMyWardrobe.cs').Path
& .\work\PrepareMine.exe $library
& $csc /nologo /codepage:65001 /reference:System.Drawing.dll "/out:$pwd\work\CheckMine.exe" (Resolve-Path 'tests/PersonalWardrobeReview.cs').Path
& .\work\CheckMine.exe (Join-Path $library '行走')
```

检查覆盖各帧的边界、头部、躯干中心、脚底高度以及迈步时的上臂和小腿变化。编译 Windows 游戏后，`--self-test` 还会检查双人切换、行走和跨房间往返。
