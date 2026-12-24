# 我们的旅行足迹

点击客厅后墙的世界地图，或走到地图前按 E。打开时会看到泰州（江苏）、徐州、千岛湖、武汉、长沙和扬州六枚红色图钉。点击图钉、地名或底部的地点按钮，就能展开这一站的相册。

- 点击「看全图」切换到世界地图。缩小时相邻的六站合并为一枚图钉，点「6 站」或「看足迹」可以回到这六个地点。用滚轮、＋ 和 − 缩放，按住鼠标拖动地图。

- 选「添加地点」，输入城市名、拼音或英文名，选中搜索结果后打开相册。
- 景点或小镇不在城市库时，直接点击地图，给图钉起名并选用当前位置。
- 点击空白明信片或「添加照片」可多选照片。左右拖动照片切换，轻拖后松手会回弹。也可点击上一张、下一张，或用左右方向键翻页。按 Esc 从相册返回地图，再按一次回到客厅。
- 手动新增的地点按添加顺序连线，预设的六个地点不推断旅行顺序。相邻图钉重叠时，放大地图或用下方可横向滚动的地点列表选取。
- Windows 将地点和照片副本保存在 `%LOCALAPPDATA%\BirthdayRoom\Travel`。Mac 版使用应用本地的 IndexedDB 数据库 `birthday-room-travel`。两个版本各自保存，不上传或同步。打包和更新游戏不包含用户的相册。

## 底图与城市

[挂画和礼盒](../图像素材/房间/room-atlas.png)是客厅背景的一部分。放大后使用[等距圆柱投影底图](../图像素材/房间/world.png)和[城市索引](../代码/cities.tsv)，离线运行。世界底图显示海岸线，局部的[旅行地图](../图像素材/房间/east.png)另有水系和省界示意。两张地图使用同一投影，局部范围为东经 98° 至 136°、北纬 20° 至 42°。城市索引按人口降序列出地名、拉丁字母名称、地区代码以及归一化的横纵坐标。可选的第六列是预设相册的展示顺序。两端均使用 `x = (经度 + 180) / 360` 和 `y = (90 - 纬度) / 180`。

海岸线取自 [Natural Earth 1:50m Land](https://www.naturalearthdata.com/downloads/50m-physical-vectors/50m-land/) 的 [world-atlas 2.0.2](https://github.com/topojson/world-atlas) 数据，按日期变更线分段绘制。城市取自 [Natural Earth 1:10m Populated Places](https://www.naturalearthdata.com/downloads/10m-cultural-vectors/10m-populated-places/)。局部地图还使用了 Natural Earth 的 [1:10m 海岸](https://www.naturalearthdata.com/downloads/10m-physical-vectors/10m-land/)、[湖泊](https://www.naturalearthdata.com/downloads/10m-physical-vectors/10m-lakes/)、[河流](https://www.naturalearthdata.com/downloads/10m-physical-vectors/10m-rivers-lake-centerlines/)和[一级行政区界线](https://www.naturalearthdata.com/downloads/10m-cultural-vectors/10m-admin-1-states-provinces/)。[千岛湖](https://en.wikipedia.org/wiki/Qiandao_Lake)以湖区坐标标记。Natural Earth 的[数据使用说明](https://www.naturalearthdata.com/about/terms-of-use/)。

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
