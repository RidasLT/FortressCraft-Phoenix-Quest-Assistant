# Run in a fresh PowerShell 7 process. Compiles the shipped HudLayout.cs; no game files or Unity needed.
# Coordinates: the assistant panel clones the tracker settings (1920x1080 reference, height match), while
# the native hotbar uses its own ConstantPixelSize panel, so its box is passed in hotbar-panel units.
$ErrorActionPreference = 'Stop'
# The shipped types are internal; only this in-memory copy is made public so PowerShell can call it.
$source = (Get-Content "$PSScriptRoot/../QuestAssistant/src/HudLayout.cs" -Raw) -replace '\binternal\b', 'public'
Add-Type -TypeDefinition $source -Language CSharp
$script:count = 0
function Pass([string]$name) { $script:count++; "PASS $name" }
function Near([double]$actual, [double]$expected, [string]$what) {
    if ([math]::Abs($actual - $expected) -gt 0.01) { throw "$what expected $expected, got $actual" }
}
function Anchor($panelW, $panelH, $x, $y, $w, $h, $inset = 0) {
    [InferSSD.HotbarAnchor]::FromPanel(0, 0, $panelW, $panelH, $x, $y, $w, $h, $inset)
}
function Inset($slice, $scale, $transform) { [InferSSD.HotbarAnchor]::FrameInset($slice, $scale, $transform) }
function Place($screenW, $screenH, $trackerRight, $trackerW, $panelH, $anchor) {
    [InferSSD.HudLayout]::Place($screenW, $screenH, $trackerRight, $trackerW, $panelH, $anchor)
}
function RowsHeight([int]$rows) { 60 + 28 * $rows }
# Our visible outline (0.5 unit above our box) and the hotbar's visible frame edge, in assistant-panel units.
function OurEdge($p, $screenH) { $screenH - $p.Bottom - [InferSSD.HudLayout]::OwnBorderInset }
function HotbarEdge($panelH, $y, $h, $inset, $screenH) { ($y + $h - $inset) / $panelH * $screenH }

# Frame inset follows the live 9-slice values and the hotbar's transform scale (UI scaling, not pixels).
$i1 = Inset 460 0.08 1
Near $i1 4.48 'inset 460 x 0.08'; Near (Inset 460 0.08 2) 8.96 'inset with x2 hotbar'
Near (Inset 460 0.16 1) 8.96 'inset with doubled slice scale'; Near (Inset 0 0 0) 4.48 'inset defaults'
Pass "frame inset = 56/460 of the bottom slice x slice-scale x hotbar scale: $i1 units at 0.08"

# 1080p: hotbar box 888x155 centred, bottom 22 (hotbar panel scale 1, live log values).
$hd = Anchor 1920 1080 516 903 888 155 $i1
$p = Place 1920 1080 1892 420 (RowsHeight 3) $hd
Near (OurEdge $p 1080) (HotbarEdge 1080 903 155 $i1 1080) 'visible edges'
Near $p.Right 28 'right margin'; Near $p.Width 420 'width'; Near $p.Bottom 25.98 'bottom'
Pass "1920x1080 visible borders aligned at y=$(OurEdge $p 1080): right=$($p.Right) bottom=$($p.Bottom) (raised 3.98 px vs box)"

# 3840x2160 (owner's display): both panels 1920x1080 units at scale 2; box from the owner's Player.log.
$uhd = Anchor 1920 1080 516 903 888 155 $i1
$p = Place 1920 1080 1892 420 (RowsHeight 3) $uhd
Near (OurEdge $p 1080) 1053.52 'visible edges'; Near $p.Right 28 'right'
$raisedPx = ($p.Bottom - 22) * 2
Near $raisedPx 7.96 'raise at 4K'
Pass "3840x2160 visible borders aligned: bottom=$($p.Bottom) units, raised $raisedPx px from the v0.1.3 test build (owner saw 6-8 px)"

# 3440x1440 ultrawide: hotbar panel 3440x1440 (scale 1) with the hotbar scaled x2 -> box ends 44 px up and
# the frame inset doubles; assistant panel 2580x1080. Different units on each side.
$i2 = Inset 460 0.08 2
$uw = Anchor 3440 1440 832 1156 1776 240 $i2
$p = Place 2580 1080 2552 420 (RowsHeight 3) $uw
Near (OurEdge $p 1080) (HotbarEdge 1440 1156 240 $i2 1080) 'visible edges'; Near $p.Right 28 'right'
Pass "cross-panel 3440x1440: visible edge y=$([math]::Round((OurEdge $p 1080),2)) on both, bottom=$([math]::Round($p.Bottom,2))"

# 1920x1200 (16:10): assistant panel 1728x1080; hotbar ends at x=1404 px, panel starts at 1422 px.
$wx = Anchor 1920 1200 516 1023 888 155 $i1
$p = Place 1728 1080 1700 420 (RowsHeight 3) $wx
Near (OurEdge $p 1080) (HotbarEdge 1200 1023 155 $i1 1080) 'visible edges'; Near $p.Right 28 'right'
Pass "1920x1200 visible borders aligned: bottom=$([math]::Round($p.Bottom,2))"

# Rebuilt-surface frame from the owner's log: panel already 3840 wide, box still laid out for 1920.
$transient = Anchor 3840 2160 516 1983 888 155 $i1
if ($transient.Known) { throw 'transient layout accepted' }
if (!(Anchor 1920 1080 516 903 888 155 $i1).Known) { throw 'settled layout rejected' }
if ((Anchor 1920 1080 516 903 888 155 200).Bottom -ne (Anchor 1920 1080 516 903 888 155 0).Bottom) { throw 'oversized inset used' }
Pass 'transient (unsettled) hotbar layout rejected; settled accepted; implausible inset ignored'

# 2560x1440: the x2 hotbar (392..2168 px) reaches under the panel (from 1963 px) -> stack above the hotbar.
$qhd = Anchor 2560 1440 392 1156 1776 240 $i2
$p = Place 1920 1080 1892 420 (RowsHeight 3) $qhd
$hotbarTop = $qhd.Top * 1080
Near $p.Bottom (1080 - $hotbarTop + 8) 'bottom above hotbar'; Near $p.Right 28 'right'
Pass "2560x1440 hotbar overlap avoided: bottom=$([math]::Round($p.Bottom,1)) = hotbar top + 8"

# A full-width container is not treated as the hotbar strip: no stacking, edges stay aligned.
$wide = Anchor 1920 1080 0 903 1920 155 $i1
$p = Place 1920 1080 1892 420 (RowsHeight 3) $wide
Near $p.Bottom 25.98 'bottom with full-width box'
Pass 'full-width hotbar container does not lift the panel'

# 1280x1024 (5:4): hotbar 842 wide reaches x=1061 px, under the panel -> stack above the hotbar top.
# Assistant panel 1350.6x1080; hotbar panel 1280x1024 converted to the same height for brevity.
$sq = Anchor 1350.6 1080 222.5 846 905.6 210.9 $i1
$p = Place 1350.6 1080 1322.6 420 (RowsHeight 3) $sq
$hotbarTop = $sq.Top * 1080
Near $p.Bottom (1080 - $hotbarTop + 8) 'bottom above hotbar'
if (1080 - $p.Bottom -gt $hotbarTop) { throw 'panel overlaps hotbar' }
Pass "narrow 5:4 avoids hotbar overlap: bottom=$([math]::Round($p.Bottom,1)) hotbarTop=$([math]::Round($hotbarTop,1))"

# Upward expansion and downward contraction: the bottom edge never moves; only the top does.
$base = Place 1920 1080 1892 420 (RowsHeight 1) $hd
$prevTop = 1080 - $base.Bottom - (RowsHeight 1)
foreach ($rows in 2..8) {
    $p = Place 1920 1080 1892 420 (RowsHeight $rows) $hd
    Near $p.Bottom $base.Bottom "bottom with $rows rows"; Near $p.Right $base.Right "right with $rows rows"
    $top = 1080 - $p.Bottom - (RowsHeight $rows)
    if (!($top -lt $prevTop)) { throw "top did not rise for $rows rows" }
    $prevTop = $top
}
Pass "upward expansion 1->8 rows: bottom fixed at $($base.Bottom), top $([math]::Round(1080 - $base.Bottom - (RowsHeight 1))) -> $prevTop"
foreach ($rows in 7..1) {
    $p = Place 1920 1080 1892 420 (RowsHeight $rows) $hd
    Near $p.Bottom $base.Bottom "bottom with $rows rows"
    $top = 1080 - $p.Bottom - (RowsHeight $rows)
    if (!($top -gt $prevTop)) { throw "top did not fall for $rows rows" }
    $prevTop = $top
}
Pass "downward contraction 8->1 rows: bottom fixed, top returns to $prevTop"

# Unknown or stale layout height (first frame) must not move the bottom edge.
$p0 = Place 1920 1080 1892 420 0 $hd
$pn = Place 1920 1080 1892 420 ([double]::NaN) $hd
Near $p0.Bottom 25.98 'bottom h=0'; Near $pn.Bottom 25.98 'bottom h=NaN'
Pass 'fixed bottom margin independent of measured height (0, NaN)'

# Clipping guards: a panel taller than the screen keeps its top on screen; width never exceeds the screen.
$p = Place 1920 1080 1892 420 1075 $hd
if (1080 - $p.Bottom - 1075 -lt -0.01) { throw 'top clipped' }
$p = Place 300 1080 1892 420 100 $hd
Near $p.Width 300 'width'; Near $p.Right 0 'right'
Pass 'clamped: tall panel stays on screen, narrow screen limits width'

# Never-measured hotbar (legacy fallback) uses the native 22/1080 offset plus the default frame inset.
$p = Place 1920 1080 1892 420 (RowsHeight 2) ([InferSSD.HotbarAnchor]::new())
Near $p.Bottom 25.98 'fallback bottom'
foreach ($bad in @((Anchor 0 1080 0 0 10 10), (Anchor 1920 1080 0 0 0 10), (Anchor 1920 1080 ([double]::NaN) 0 10 10))) {
    if ($bad.Known) { throw 'invalid measurement accepted' }
}
if ((Anchor 1920 1080 516 903 888 155 $i1).Differs($hd)) { throw 'identical anchors reported different' }
if (!(Anchor 2560 1440 392 1156 1776 240 $i2).Differs($hd)) { throw 'resolution change not detected' }
Pass 'fallback anchor, invalid measurements rejected, resolution change detected'

# ---- v0.1.4: production-chain sections (Insert into, Collect/Produce, Destination) ----
function Est([int]$rows, [int]$sections) { [InferSSD.HudLayout]::EstimatedHeight($rows, $sections) }
foreach ($n in 0..8) { Near (Est $n 0) (RowsHeight $n) "flat estimate $n rows" }
# Copper Coil chain: 1 material + machine, product and destination sections.
$coil = Est 1 3
Near $coil (25 + 10 + 28 + 20 + 3 * 48) 'coil chain estimate'
if (!((Est 1 1) -lt (Est 1 2) -and (Est 1 2) -lt (Est 1 3) -and (Est 1 0) -lt (Est 1 1))) { throw 'sections do not add height' }
Pass "flat estimate unchanged (60 + 28n); coil chain 1 row + 3 sections = $coil units"

$base = Place 1920 1080 1892 420 (Est 1 0) $hd
$prevTop = 1080 - $base.Bottom - (Est 1 0)
foreach ($layout in @(@(1,1), @(1,2), @(1,3), @(2,3), @(3,3))) {
    $h = Est $layout[0] $layout[1]
    $p = Place 1920 1080 1892 420 $h $hd
    Near $p.Bottom $base.Bottom "bottom with $($layout -join '/')"; Near $p.Right $base.Right "right with $($layout -join '/')"
    $top = 1080 - $p.Bottom - $h
    if (!($top -lt $prevTop)) { throw "top did not rise for $($layout -join '/')" }
    $prevTop = $top
}
Pass "chain sections expand upward only: bottom fixed at $($base.Bottom), top -> $([math]::Round($prevTop,1)) for 3 rows + 3 sections"

# Quest transitions alternate layouts; the visible bottom edge never moves (1080p and 4K panel units).
foreach ($h in @((Est 1 3), (Est 3 0), (Est 3 2), (Est 5 0), (Est 1 3))) {
    $p = Place 1920 1080 1892 420 $h $hd
    Near (OurEdge $p 1080) (HotbarEdge 1080 903 155 $i1 1080) "visible edge with height $h"
    if (1080 - $p.Bottom - $h -lt 0) { throw "chain panel top clipped at height $h" }
}
Pass 'chain <-> flat transitions keep the border on the hotbar edge and the top on screen'

# Where the hotbar reaches under the panel (2560x1440, 5:4), the chain panel still stacks above it.
foreach ($case in @(@($qhd, 1920), @($sq, 1350.6))) {
    $a = $case[0]; $w = $case[1]
    $p = Place $w 1080 ($w - 28) 420 (Est 1 3) $a
    $hotbarTop = $a.Top * 1080
    if (1080 - $p.Bottom -gt $hotbarTop + 0.01) { throw "chain panel overlaps hotbar at width $w" }
    if (1080 - $p.Bottom - (Est 1 3) -lt 0) { throw "chain panel clipped at width $w" }
}
Pass 'chain panel stacks above an overlapping hotbar (1440p x2, 5:4) without clipping'

# ---- Visibility: snapshots of the game's own state, never key presses ----
function Hud([bool]$active = $true, [bool]$hotbar = $true, [bool]$hud = $true, [bool]$shot = $false,
             [bool]$picker = $false, [bool]$found = $true, [bool]$displayed = $true) {
    $s = [InferSSD.NativeHud]::new()
    $s.HotbarActive = $active; $s.HotBarShown = $hotbar; $s.HudShown = $hud; $s.Screenshot = $shot
    $s.BlockPicker = $picker; $s.SurfaceFound = $found; $s.SurfaceDisplayed = $displayed
    $s
}
$normal = Hud
$scanner = Hud -active $false -hotbar $false -found $false -displayed $false   # Weapon rule HideHotBar
$scannerFirstFrame = Hud -active $true -hotbar $false                          # rule flipped, object not yet off
$rebuilding = Hud -found $false -displayed $false                              # surface recreated this frame
$hudOff = Hud -active $false -hud $false -found $false -displayed $false
$v = [InferSSD.HudVisibility]::new()
function Step($state, [bool]$visible, [bool]$refresh, [string]$what) {
    $r = $false
    $shown = $v.Step($state, [ref]$r)
    if ($shown -ne $visible -or $r -ne $refresh) { throw "$what expected visible=$visible refresh=$refresh, got $shown/$r" }
}
Step $normal $true $true 'first gameplay frame'
Step $normal $true $false 'steady gameplay'
Step $scannerFirstFrame $false $false 'scanner rule same frame'
Step $scanner $false $false 'scanner active'
Step $rebuilding $true $true 'build gun, hotbar surface rebuilding'
Step $normal $true $false 'build gun, surface bound'
Pass 'scanner hides panel, build gun restores it with one content refresh'

$refreshes = 0
foreach ($i in 1..50) {
    foreach ($state in @($scannerFirstFrame, $scanner, $scanner, $rebuilding, $normal, $normal)) {
        $r = $false; $null = $v.Step($state, [ref]$r); if ($r) { $refreshes++ }
        if ($v.Shown -ne [InferSSD.HudVisibility]::Visible($state)) { throw "desync on cycle $i" }
    }
}
if ($refreshes -ne 50) { throw "expected 50 refreshes, got $refreshes" }
Pass "50 scanner cycles: no desync, exactly $refreshes refreshes (one per reappearance)"

Step $hudOff $false $false 'native HUD hidden'
Step $hudOff $false $false 'native HUD still hidden'
Step $normal $true $true 'native HUD restored'
Step (Hud -displayed $false) $false $false 'surface reports display:none'
Step $normal $true $true 'surface displayed again'
Step (Hud -shot $true) $false $false 'screenshot mode'
Step $normal $true $true 'after screenshot'
Step (Hud -picker $true) $false $false 'block picker open'
Step (Hud -hotbar $false) $false $false 'pause (HideHotBar rule)'
Step $normal $true $true 'resumed'
Pass 'native HUD, hotbar display:none, screenshot, block picker and pause all hide; each restore refreshes'

# World lifecycle: UIOverlay.Release resets visibility; loading frames have no hotbar object.
Step $normal $true $false 'in world'
$v.Reset()
Step (Hud -active $false -found $false -displayed $false) $false $false 'MainMenu / loading'
Step $rebuilding $true $true 'second world, first hotbar frame'
Step $normal $true $false 'second world steady'
$v.Reset()
Step $normal $true $true 'world swap without hidden frame still refreshes'
Pass 'world transitions: reset, hidden while loading, refresh on first visible frame'

# v0.1.4 content changes (flat -> chain -> flat) happen only on visible ticks; visibility alone decides
# hide/show, and every reappearance still triggers exactly one refresh before the panel is revealed.
$v.Reset()
$refreshes = 0; $contentTicks = 0
foreach ($i in 1..20) {
    foreach ($state in @($normal, $normal, $scanner, $rebuilding, $normal, $hudOff, $normal)) {
        $r = $false; $shown = $v.Step($state, [ref]$r)
        if ($r) { $refreshes++ }
        if ($shown) { $contentTicks++ }
        if ($shown -ne [InferSSD.HudVisibility]::Visible($state)) { throw "chain cycle $i desync" }
    }
}
if ($refreshes -ne 41) { throw "expected 41 refreshes, got $refreshes" }
Pass "chain panel: 20 scanner/HUD-off cycles, $refreshes refreshes (one per reappearance), $contentTicks visible ticks"

"$script:count HUD checks passed"
