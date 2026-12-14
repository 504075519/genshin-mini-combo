$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
Add-Type -AssemblyName System.Drawing
$sizes = 16,24,32,48,64,128,256
$src = [Drawing.Bitmap]::FromFile("$PSScriptRoot\portrait.png")
$writer = [IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\app.ico"))
$buffers = @()
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Count)
    $offset=6+16*$sizes.Count
    foreach ($n in $sizes) {
        $bmp=[Drawing.Bitmap]::new($n,$n)
        $g=[Drawing.Graphics]::FromImage($bmp)
        $g.InterpolationMode='HighQualityBicubic'
        $g.DrawImage($src,0,0,$n,$n)
        $g.Dispose()
        $buf=[IO.MemoryStream]::new()
        $bmp.Save($buf,[Drawing.Imaging.ImageFormat]::Png)
        $bmp.Dispose()
        $buffers+=,$buf.ToArray()
        $writer.Write([byte]($n%256))
        $writer.Write([byte]($n%256))
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([int]$buf.Length)
        $writer.Write([int]$offset)
        $offset+=$buf.Length
        $buf.Dispose()
    }
    foreach ($b in $buffers) { $writer.Write([byte[]]$b) }
} finally { $writer.Dispose()
    $src.Dispose()
}
$compiler="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$flags=@('/nologo','/platform:x64','/codepage:65001','/optimize+','/reference:System.Web.Extensions.dll','/win32icon:app.ico','/resource:skirk-art.png,skirk.png','/resource:weisna-art.png,weisna.png','/resource:mavuika-art.png,mavuika.png','/resource:mavuika-plan.json,mavuika.json','/resource:skirk-plan.json,plan.json','/resource:weisna-plans.json,weisna.json','Engine.cs','Tray.cs','Binding.cs','Visual.cs','Mavuika.cs')
& $compiler /target:exe /define:TEST /out:Check.exe @flags Test.cs
if ($LASTEXITCODE) {exit 1}
& .\Check.exe
if ($LASTEXITCODE) {exit 1}
& $compiler /target:winexe /win32manifest:app.manifest /out:SkirkTray.exe @flags
exit $LASTEXITCODE
