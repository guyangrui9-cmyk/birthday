# Windows outfit animation audit — 2026-11-20

Scope: 21 outfits, front/side/back, one idle pose + 32 full-cycle poses + 12 start/stop amplitude poses = 2,835 rendered poses. Each view was also inspected as a rendered contact sheet. This is validation of sampled poses, not a claim that no visual defect can ever occur.

Checks: unchanged idle/head pixels; visible upper-arm and calf motion where applicable; continuous arm deformation; stable side torso; solid reconstructed underarm backing for dedicated rigs; garment/inner-leg seam checks. Holding-bear outfit retains its holding pose.

Repairs: narrowed side-arm influence to exclude the chest; removed low sleeves and wrists from the leg animation layer to avoid double motion. The new stable-torso regression failed before the repair and passed afterwards.

| Outfit | Front | Side | Back | Arm handling |
|---|---|---|---|---|
| 01-船长制服 | Pass | Pass | Pass | Bounded continuous arm motion |
| 02-运动外套 | Pass | Pass | Pass | Bounded continuous arm motion |
| 03-灰色针织衫 | Pass | Pass | Pass | Bounded continuous arm motion |
| 04-小熊围巾 | Pass | Pass | Pass | Holding pose |
| 05-皇冠生日礼服 | Pass | Pass | Pass | Bounded continuous arm motion |
| 06-蓝色针织衫 | Pass | Pass | Pass | Bounded continuous arm motion |
| 07-白色羽饰帽 | Pass | Pass | Pass | Bounded continuous arm motion |
| 08-波点裙与相机 | Pass | Pass | Pass | Reduced swing around camera |
| 09-白色蝴蝶结上衣 | Pass | Pass | Pass | Bounded continuous arm motion |
| 10-白羽绒服与百褶裙 | Pass | Pass | Pass | Bounded continuous arm motion |
| 11-珍珠亮片裙 | Pass | Pass | Pass | Bounded continuous arm motion |
| 12-奶油色冬装 | Pass | Pass | Pass | Bounded continuous arm motion |
| 13-白羽绒服与格纹围巾 | Pass | Pass | Pass | Bounded continuous arm motion |
| 14-白色毛领连帽外套 | Pass | Pass | Pass | Bounded continuous arm motion |
| 15-黑帽与炭灰大衣 | Pass | Pass | Pass | Bounded continuous arm motion |
| 16-米白T恤与牛仔裤 | Pass | Pass | Pass | Bounded continuous arm motion |
| 17-橄榄色运动外套 | Pass | Pass | Pass | Dedicated side arm + reconstructed torso |
| 18-浅蓝无袖上衣 | Pass | Pass | Pass | Dedicated side arm + reconstructed torso |
| 19-黑色露肩上衣 | Pass | Pass | Pass | Bounded continuous arm motion |
| 20-浅蓝连帽卫衣 | Pass | Pass | Pass | Bounded continuous arm motion |
| 21-奶油色运动套装 | Pass | Pass | Pass | Bounded continuous arm motion |
