Add-Type -AssemblyName System.Drawing

function Create-AppIcon {
    param([string]$outputPath)

    $sizes = @(256, 128, 64, 48, 32, 24, 16)
    $pngStreams = @()

    foreach ($size in $sizes) {
        $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.Clear([System.Drawing.Color]::Transparent)

        $scale = $size / 256.0

        # 1. Background Rounded Tile (Catppuccin Deep Gradient)
        $tileRect = New-Object System.Drawing.RectangleF (10 * $scale), (10 * $scale), (236 * $scale), (236 * $scale)
        $radius = 52 * $scale
        $path = New-Object System.Drawing.Drawing2D.GraphicsPath
        $path.AddArc($tileRect.X, $tileRect.Y, $radius, $radius, 180, 90)
        $path.AddArc($tileRect.Right - $radius, $tileRect.Y, $radius, $radius, 270, 90)
        $path.AddArc($tileRect.Right - $radius, $tileRect.Bottom - $radius, $radius, $radius, 0, 90)
        $path.AddArc($tileRect.X, $tileRect.Bottom - $radius, $radius, $radius, 90, 90)
        $path.CloseFigure()

        # Background Gradient Brush (Indigo to Deep Violet)
        $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            (New-Object System.Drawing.PointF(0, 0)),
            (New-Object System.Drawing.PointF($size, $size)),
            [System.Drawing.Color]::FromArgb(255, 30, 30, 46),   # #1E1E2E
            [System.Drawing.Color]::FromArgb(255, 17, 17, 27)    # #11111B
        )
        $g.FillPath($bgBrush, $path)

        # Tile Outer Border
        $borderPen = New-Object System.Drawing.Pen(
            [System.Drawing.Color]::FromArgb(180, 137, 180, 250), # #89B4FA
            (5 * $scale)
        )
        $g.DrawPath($borderPen, $path)

        # 2. Back File/Media Card (Duplicate - Coral/Red Tint)
        $backCardRect = New-Object System.Drawing.RectangleF (52 * $scale), (45 * $scale), (95 * $scale), (120 * $scale)
        $cardRadius = 16 * $scale
        $backPath = New-Object System.Drawing.Drawing2D.GraphicsPath
        $backPath.AddArc($backCardRect.X, $backCardRect.Y, $cardRadius, $cardRadius, 180, 90)
        $backPath.AddArc($backCardRect.Right - $cardRadius, $backCardRect.Y, $cardRadius, $cardRadius, 270, 90)
        $backPath.AddArc($backCardRect.Right - $cardRadius, $backCardRect.Bottom - $cardRadius, $cardRadius, $cardRadius, 0, 90)
        $backPath.AddArc($backCardRect.X, $backCardRect.Bottom - $cardRadius, $cardRadius, $cardRadius, 90, 90)
        $backPath.CloseFigure()

        $backCardBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            (New-Object System.Drawing.PointF($backCardRect.X, $backCardRect.Y)),
            (New-Object System.Drawing.PointF($backCardRect.Right, $backCardRect.Bottom)),
            [System.Drawing.Color]::FromArgb(220, 243, 139, 168), # #F38BA8 (Red/Peach)
            [System.Drawing.Color]::FromArgb(190, 235, 160, 172)
        )
        $g.FillPath($backCardBrush, $backPath)
        $backPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 243, 139, 168), (3 * $scale))
        $g.DrawPath($backPen, $backPath)

        # 3. Front File/Media Card (Original - Emerald/Cyan Tint)
        $frontCardRect = New-Object System.Drawing.RectangleF (80 * $scale), (72 * $scale), (95 * $scale), (120 * $scale)
        $frontPath = New-Object System.Drawing.Drawing2D.GraphicsPath
        $frontPath.AddArc($frontCardRect.X, $frontCardRect.Y, $cardRadius, $cardRadius, 180, 90)
        $frontPath.AddArc($frontCardRect.Right - $cardRadius, $frontCardRect.Y, $cardRadius, $cardRadius, 270, 90)
        $frontPath.AddArc($frontCardRect.Right - $cardRadius, $frontCardRect.Bottom - $cardRadius, $cardRadius, $cardRadius, 0, 90)
        $frontPath.AddArc($frontCardRect.X, $frontCardRect.Bottom - $cardRadius, $cardRadius, $cardRadius, 90, 90)
        $frontPath.CloseFigure()

        $frontCardBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            (New-Object System.Drawing.PointF($frontCardRect.X, $frontCardRect.Y)),
            (New-Object System.Drawing.PointF($frontCardRect.Right, $frontCardRect.Bottom)),
            [System.Drawing.Color]::FromArgb(240, 166, 227, 161), # #A6E3A1 (Green)
            [System.Drawing.Color]::FromArgb(210, 148, 226, 213)  # #94E2D5 (Teal)
        )
        $g.FillPath($frontCardBrush, $frontPath)
        $frontPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 255, 255, 255), (3.5 * $scale))
        $g.DrawPath($frontPen, $frontPath)

        # Horizontal accent lines on front card
        $linePen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(180, 24, 24, 37), (4 * $scale))
        $g.DrawLine($linePen, ($frontCardRect.X + 16 * $scale), ($frontCardRect.Y + 28 * $scale), ($frontCardRect.Right - 16 * $scale), ($frontCardRect.Y + 28 * $scale))
        $g.DrawLine($linePen, ($frontCardRect.X + 16 * $scale), ($frontCardRect.Y + 44 * $scale), ($frontCardRect.Right - 28 * $scale), ($frontCardRect.Y + 44 * $scale))
        $g.DrawLine($linePen, ($frontCardRect.X + 16 * $scale), ($frontCardRect.Y + 60 * $scale), ($frontCardRect.Right - 38 * $scale), ($frontCardRect.Y + 60 * $scale))

        # 4. Magnifying Glass / Laser Scanner overlay (Diagonal)
        $glassCenterX = 158 * $scale
        $glassCenterY = 145 * $scale
        $glassRadius = 38 * $scale

        # Glass Rim
        $glassPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 137, 180, 250), (9 * $scale))
        $g.DrawEllipse($glassPen, ($glassCenterX - $glassRadius), ($glassCenterY - $glassRadius), ($glassRadius * 2), ($glassRadius * 2))

        # Glass Lens fill (semi-transparent glowing cyan)
        $lensBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(70, 137, 220, 250))
        $g.FillEllipse($lensBrush, ($glassCenterX - $glassRadius), ($glassCenterY - $glassRadius), ($glassRadius * 2), ($glassRadius * 2))

        # Handle
        $handlePen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 203, 166, 247), (13 * $scale))
        $handlePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $handlePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
        $g.DrawLine($handlePen, ($glassCenterX + $glassRadius * 0.7), ($glassCenterY + $glassRadius * 0.7), (218 * $scale), (205 * $scale))

        # Slayer Spark / Star in Lens
        $sparkBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 255, 255, 255))
        $g.FillEllipse($sparkBrush, ($glassCenterX - 14 * $scale), ($glassCenterY - 14 * $scale), (10 * $scale), (10 * $scale))

        $g.Dispose()

        # Save as PNG stream
        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $pngStreams += ,@($size, $ms.ToArray())
        $bmp.Dispose()
    }

    # Write multi-size ICO binary
    $fs = [System.IO.File]::Create($outputPath)
    $bw = New-Object System.IO.BinaryWriter($fs)

    # ICONDIR
    $bw.Write([uint16]0) # Reserved
    $bw.Write([uint16]1) # Type (1 = ICO)
    $bw.Write([uint16]$pngStreams.Count) # Count

    $offset = 6 + ($pngStreams.Count * 16)

    foreach ($item in $pngStreams) {
        $s = $item[0]
        $bytes = $item[1]

        $bWidth = if ($s -ge 256) { 0 } else { [byte]$s }
        $bHeight = if ($s -ge 256) { 0 } else { [byte]$s }

        $bw.Write([byte]$bWidth)
        $bw.Write([byte]$bHeight)
        $bw.Write([byte]0)   # Color count
        $bw.Write([byte]0)   # Reserved
        $bw.Write([uint16]1) # Planes
        $bw.Write([uint16]32) # Bit count
        $bw.Write([uint32]$bytes.Length) # BytesInRes
        $bw.Write([uint32]$offset)       # ImageOffset

        $offset += $bytes.Length
    }

    foreach ($item in $pngStreams) {
        $bytes = $item[1]
        $bw.Write($bytes)
    }

    $bw.Flush()
    $bw.Close()
    $fs.Close()
}

$target = "D:\Projeler\DuplicateSlayer\src\DuplicateSlayer.App\app.ico"
Create-AppIcon -outputPath $target
Write-Host "Created app.ico successfully at $target, size: $((Get-Item $target).Length) bytes"
