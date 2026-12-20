# Generates clean 16x16 + 32x32 32-bit ARGB .ico files:
#  - app.ico (active state: crisp monitor + desktop icons)
#  - app_paused.ico (paused state: dimmed monitor + pause bars)
Add-Type -AssemblyName System.Drawing

function New-IconPngBytes {
    param(
        [int]$Size,
        [bool]$Paused
    )

    $bmp = New-Object System.Drawing.Bitmap($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = $Size / 32.0

    # Monitor frame
    if ($Paused) {
        $bgColor = [System.Drawing.Color]::FromArgb(220, 38, 42, 50)
        $borderColor = [System.Drawing.Color]::FromArgb(220, 148, 163, 184)
        $standColor = [System.Drawing.Color]::FromArgb(190, 120, 130, 145)
    } else {
        $bgColor = [System.Drawing.Color]::FromArgb(255, 30, 41, 59)
        $borderColor = [System.Drawing.Color]::FromArgb(255, 96, 165, 250)
        $standColor = [System.Drawing.Color]::FromArgb(255, 148, 163, 184)
    }

    $bgBrush = New-Object System.Drawing.SolidBrush($bgColor)
    $borderPen = New-Object System.Drawing.Pen($borderColor, [Math]::Max(1.0, 2.0 * $s))
    $rect = New-Object System.Drawing.RectangleF((2 * $s), (3 * $s), (28 * $s), (21 * $s))
    $g.FillRectangle($bgBrush, $rect)
    $g.DrawRectangle($borderPen, $rect.X, $rect.Y, $rect.Width, $rect.Height)

    # Stand
    $standBrush = New-Object System.Drawing.SolidBrush($standColor)
    $g.FillRectangle($standBrush, [float](13 * $s), [float](24 * $s), [float](6 * $s), [float](3 * $s))
    $g.FillRectangle($standBrush, [float](9 * $s), [float](27 * $s), [float](14 * $s), [float](2.2 * $s))

    if ($Paused) {
        # Crisp amber pause bars in center of monitor
        $pauseBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 251, 191, 36))
        $barW = [float](3.4 * $s)
        $barH = [float](11.0 * $s)
        $g.FillRectangle($pauseBrush, [float](11.2 * $s), [float](8.0 * $s), $barW, $barH)
        $g.FillRectangle($pauseBrush, [float](17.4 * $s), [float](8.0 * $s), $barW, $barH)
        $pauseBrush.Dispose()
    } else {
        # 2x2 subtle desktop icon squares
        $iconBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 56, 189, 248))
        $dimBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(140, 148, 163, 184))
        $sq = [float](4.2 * $s)
        $g.FillRectangle($iconBrush, [float](6 * $s),  [float](7 * $s),  $sq, $sq)
        $g.FillRectangle($dimBrush,  [float](13 * $s), [float](7 * $s),  $sq, $sq)
        $g.FillRectangle($dimBrush,  [float](6 * $s),  [float](14 * $s), $sq, $sq)
        $g.FillRectangle($iconBrush, [float](13 * $s), [float](14 * $s), $sq, $sq)
        $iconBrush.Dispose()
        $dimBrush.Dispose()
    }

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bytes = $ms.ToArray()

    $ms.Dispose()
    $standBrush.Dispose()
    $borderPen.Dispose()
    $bgBrush.Dispose()
    $g.Dispose()
    $bmp.Dispose()
    return ,$bytes
}

function Write-IcoFile {
    param(
        [string]$OutPath,
        [bool]$Paused
    )

    $png16 = New-IconPngBytes -Size 16 -Paused $Paused
    $png32 = New-IconPngBytes -Size 32 -Paused $Paused
    $entries = @(
        @{ Size = 16; Data = $png16 },
        @{ Size = 32; Data = $png32 }
    )

    $fs = [System.IO.File]::Create($OutPath)
    $bw = New-Object System.IO.BinaryWriter($fs)

    # ICONDIR header
    $bw.Write([uint16]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]$entries.Count)

    $offset = 6 + (16 * $entries.Count)
    foreach ($e in $entries) {
        $dim = [byte]$e.Size
        $bw.Write($dim)              # width
        $bw.Write($dim)              # height
        $bw.Write([byte]0)           # color count
        $bw.Write([byte]0)           # reserved
        $bw.Write([uint16]1)         # planes
        $bw.Write([uint16]32)        # bit count
        $bw.Write([uint32]$e.Data.Length)
        $bw.Write([uint32]$offset)
        $offset += $e.Data.Length
    }

    foreach ($e in $entries) {
        $bw.Write($e.Data)
    }

    $bw.Dispose()
    $fs.Dispose()
    Write-Output "Created $OutPath ($((Get-Item $OutPath).Length) bytes)"
}

Write-IcoFile -OutPath (Join-Path $PSScriptRoot "app.ico") -Paused $false
Write-IcoFile -OutPath (Join-Path $PSScriptRoot "app_paused.ico") -Paused $true
