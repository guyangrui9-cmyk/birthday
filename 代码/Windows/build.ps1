$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$assets = Join-Path $root '图像素材'
$csc = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$exe = Join-Path $root '我们的小屋.exe'
$room = Join-Path $assets '房间/room-atlas.png'
$map = Join-Path $assets '房间/world.png'
$mine = Get-ChildItem -LiteralPath (Join-Path $assets '人物/我的衣橱/行走') -Filter '*.png' | Sort-Object Name | ForEach-Object { "/resource:$($_.FullName),mine/$($_.Name)" }
$outfitFiles = Get-ChildItem -LiteralPath (Join-Path $assets '人物/游戏装扮') -Filter '*.png' | Sort-Object Name
$outfits = $outfitFiles | ForEach-Object { "/resource:$($_.FullName),outfit/$($_.Name)"; "/resource:$(Join-Path $assets ('人物/侧面装扮/' + $_.Name)),outfit-side/$($_.Name)"; "/resource:$(Join-Path $assets ('人物/背面装扮/' + $_.Name)),outfit-back/$($_.Name)" }
& $csc /nologo /target:winexe "/out:$exe" "/resource:$(Join-Path $root '代码/walk-profiles.csv'),walk-profiles.csv" "/resource:$room,room.png" "/resource:$(Join-Path $assets '房间/gaming-room-game.png'),gaming-room.png" "/resource:$map,map.png" "/resource:$(Join-Path $assets '房间/east.png'),east.png" "/resource:$(Join-Path $root '代码/cities.tsv'),cities.tsv" "/resource:$(Join-Path $assets '人物/小狗/dog-game.png'),dog.png" @mine /reference:System.Windows.Forms.dll /reference:System.Drawing.dll @outfits (Join-Path $PSScriptRoot 'Game.cs') (Join-Path $PSScriptRoot 'Travel.cs') (Join-Path $PSScriptRoot 'TravelAlbum.cs') (Join-Path $PSScriptRoot 'GamingRoom.cs') (Join-Path $PSScriptRoot 'Wardrobe.cs') (Join-Path $PSScriptRoot 'WalkMotion.cs')
if ($LASTEXITCODE -ne 0) { throw 'Game compilation failed.' }
Get-Item -LiteralPath $exe
