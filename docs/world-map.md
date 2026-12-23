# 我们的旅行足迹

点击客厅后墙的世界地图，或走到地图前按 E。用鼠标滚轮、＋ 和 − 缩放，按住鼠标拖动。点击「看全图」可以回到世界视图。

- 选「添加第一站」或「添加地点」，输入城市名、拼音或英文名，选中搜索结果后打开相册。
- 景点或小镇不在城市库时，直接点击地图，给图钉起名并选用当前位置。
- 进入相册后可多选照片。点击上一张、下一张，或用左右方向键翻页。按 Esc 从相册返回地图，再按一次回到客厅。
- 地图按添加顺序连线。相邻图钉重叠时，放大地图或用下方可横向滚动的地点列表选取。
- Windows 将地点和照片副本保存在 `%LOCALAPPDATA%\BirthdayRoom\Travel`。Mac 版使用应用本地的 IndexedDB 数据库 `birthday-room-travel`。两个版本各自保存，不上传或同步。打包和更新游戏不包含用户的相册。

## 底图与城市

[挂画和礼盒](../图像素材/房间/room-atlas.png)是客厅背景的一部分。放大后使用[等距圆柱投影底图](../图像素材/房间/world.png)和[城市索引](../代码/cities.tsv)，离线运行。底图显示海岸线，不表示行政边界。城市索引按人口降序列出地名、拉丁字母名称、地区代码以及归一化的横纵坐标。两端均使用 `x = (经度 + 180) / 360` 和 `y = (90 - 纬度) / 180`。

海岸线取自 [Natural Earth 1:50m Land](https://www.naturalearthdata.com/downloads/50m-physical-vectors/50m-land/) 的 [world-atlas 2.0.2](https://github.com/topojson/world-atlas) 数据，按日期变更线分段绘制。城市取自 [Natural Earth 1:10m Populated Places](https://www.naturalearthdata.com/downloads/10m-cultural-vectors/10m-populated-places/)。Natural Earth 的[数据使用说明](https://www.naturalearthdata.com/about/terms-of-use/)。

### world-atlas

Copyright 2013-2019 Michael Bostock

Permission to use, copy, modify, and/or distribute this software for any purpose
with or without fee is hereby granted, provided that the above copyright notice
and this permission notice appear in all copies.

THE SOFTWARE IS PROVIDED "AS IS" AND THE AUTHOR DISCLAIMS ALL WARRANTIES WITH
REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED WARRANTIES OF MERCHANTABILITY AND
FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR ANY SPECIAL, DIRECT,
INDIRECT, OR CONSEQUENTIAL DAMAGES OR ANY DAMAGES WHATSOEVER RESULTING FROM LOSS
OF USE, DATA OR PROFITS, WHETHER IN AN ACTION OF CONTRACT, NEGLIGENCE OR OTHER
TORTIOUS ACTION, ARISING OUT OF OR IN CONNECTION WITH THE USE OR PERFORMANCE OF
THIS SOFTWARE.
