# Builds Assets/app.ico (one 128 px PNG-compressed image) from the first frame of the normal animation.
Add-Type -AssemblyName System.Drawing
$assets = Join-Path $PSScriptRoot '..\src\ClaudeUsageWidget\Assets'
$sheet = [Drawing.Bitmap]::FromFile((Resolve-Path (Join-Path $assets 'anim-normal-1.png')))
$frame = New-Object Drawing.Bitmap 128, 128
$g = [Drawing.Graphics]::FromImage($frame)
$g.DrawImage($sheet, (New-Object Drawing.Rectangle 0, 0, 128, 128), (New-Object Drawing.Rectangle 0, 0, 128, 128), 'Pixel')
$ms = New-Object IO.MemoryStream; $frame.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $png = $ms.ToArray()
$out = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]1)
$w.Write([byte]128); $w.Write([byte]128); $w.Write([byte]0); $w.Write([byte]0)
$w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$png.Length); $w.Write([uint32]22)
$w.Write($png); $w.Flush()
[IO.File]::WriteAllBytes((Join-Path (Resolve-Path $assets) 'app.ico'), $out.ToArray())
$sheet.Dispose()
