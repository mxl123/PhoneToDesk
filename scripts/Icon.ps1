# Render the launcher artwork at each shell icon size.
param([Parameter(Mandatory)][string]$Path)
Add-Type -AssemblyName System.Drawing
$icons = foreach ($size in 16,24,32,48,64,128,256) {
    $bitmap = [Drawing.Bitmap]::new($size,$size)
    $g = [Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = 'AntiAlias'
    $g.ScaleTransform($size/256.0,$size/256.0)
    $shape = [Drawing.Drawing2D.GraphicsPath]::new()
    foreach ($arc in @(@(4,4,180),@(140,4,270),@(140,140,0),@(4,140,90))) {
        $shape.AddArc($arc[0],$arc[1],112,112,$arc[2],90)
    }
    $shape.CloseFigure()
    $brush = [Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Rectangle]::new(0,0,256,256),
        [Drawing.Color]::FromArgb(45,152,255),[Drawing.Color]::FromArgb(41,58,194),65.0)
    $g.FillPath($brush,$shape)
    $pen = [Drawing.Pen]::new([Drawing.Color]::White,16)
    $pen.StartCap = $pen.EndCap = 'Round'
    $pen.LineJoin = 'Round'
    $g.DrawLines($pen,[Drawing.Point[]]@(
        [Drawing.Point]::new(76,162),[Drawing.Point]::new(46,162),[Drawing.Point]::new(46,64),
        [Drawing.Point]::new(210,64),[Drawing.Point]::new(210,162),[Drawing.Point]::new(180,162)))
    $g.FillPolygon([Drawing.Brushes]::White,[Drawing.Point[]]@([Drawing.Point]::new(128,117),
        [Drawing.Point]::new(69,196),[Drawing.Point]::new(187,196)))
    $ms = [IO.MemoryStream]::new()
    $bitmap.Save($ms,[Drawing.Imaging.ImageFormat]::Png)
    [pscustomobject]@{ Size=$size; Bytes=$ms.ToArray() }
    $ms.Dispose(); $pen.Dispose(); $brush.Dispose(); $shape.Dispose(); $g.Dispose(); $bitmap.Dispose()
}
$writer = [IO.BinaryWriter]::new([IO.File]::Create($Path))
try {
    $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$icons.Count)
    $offset = 6 + $icons.Count*16
    foreach ($icon in $icons) {
        $writer.Write([byte]($icon.Size % 256)); $writer.Write([byte]($icon.Size % 256))
        $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]32)
        $writer.Write([int]$icon.Bytes.Length); $writer.Write([int]$offset)
        $offset += $icon.Bytes.Length
    }
    foreach ($icon in $icons) { $writer.Write([byte[]]$icon.Bytes) }
} finally { $writer.Dispose() }
