# ZeroWalker 内容表校验：字段齐全、类型正确、数值在合理区间。
# 用法： powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools\verify-content.ps1
# 通过标准：所有行都是 PASS，退出码 0。

$ErrorActionPreference = 'Stop'
$script:failCount = 0

function Pass($message) {
    Write-Host ("PASS  " + $message)
}

function Fail($message) {
    Write-Host ("FAIL  " + $message) -ForegroundColor Red
    $script:failCount++
}

function ToNumber($value) {
    if ($value -is [bool]) { return $null }
    if ($value -is [string]) { return $null }
    try { return [double]$value } catch { return $null }
}

function Check-Range($label, $value, $min, $max) {
    $number = ToNumber $value
    if ($null -eq $number) {
        Fail ($label + " 不是数字：" + $value)
        return
    }
    if ($number -lt $min -or $number -gt $max) {
        Fail ($label + " = " + $number + " 超出范围 [" + $min + ", " + $max + "]")
        return
    }
    Pass ($label + " = " + $number)
}

function Check-Text($label, $value) {
    if ([string]::IsNullOrWhiteSpace([string]$value)) {
        Fail ($label + " 不能为空")
        return
    }
    Pass ($label + " = " + $value)
}

function Check-Bool($label, $value) {
    if ($value -is [bool]) {
        Pass ($label + " = " + $value)
        return
    }
    Fail ($label + " 应为 true/false，实际：" + $value)
}

function Check-Color($label, $color) {
    if ($null -eq $color) {
        Fail ($label + " 缺失")
        return
    }
    foreach ($axis in @('r', 'g', 'b', 'a')) {
        if ($null -eq $color.PSObject.Properties[$axis]) {
            Fail ($label + "." + $axis + " 缺失")
            return
        }
        Check-Range ($label + "." + $axis) $color.$axis 0 1
    }
}

function Check-Flash($label, $flash) {
    if ($null -eq $flash) {
        Fail ($label + " 缺失")
        return
    }
    Check-Range ($label + ".duration") $flash.duration 0.001 5
    Check-Range ($label + ".startScale") $flash.startScale 0.01 20
    Check-Range ($label + ".endScale") $flash.endScale 0.01 20
}

function Check-Vec3($label, $vector, $min, $max) {
    if ($null -eq $vector) {
        Fail ($label + " 缺失")
        return
    }
    foreach ($axis in @('x', 'y', 'z')) {
        if ($null -eq $vector.PSObject.Properties[$axis]) {
            Fail ($label + "." + $axis + " 缺失")
            return
        }
        Check-Range ($label + "." + $axis) $vector.$axis $min $max
    }
}

function Check-FieldSet($label, $object, $fields) {
    if ($null -eq $object) {
        Fail ($label + " 缺失")
        return
    }
    $actual = @($object.PSObject.Properties.Name)
    $bad = @()
    foreach ($field in $fields) {
        if ($actual -notcontains $field) { $bad += ("缺少 " + $field) }
    }
    foreach ($field in $actual) {
        if ($fields -notcontains $field) { $bad += ("多出 " + $field) }
    }
    if ($bad.Count -eq 0) {
        Pass ($label + " 字段齐全")
    }
    else {
        Fail ($label + "：" + ($bad -join '，'))
    }
}

$root = Split-Path -Parent $PSScriptRoot
$dataDir = Join-Path $root 'Assets\Resources\Content\data'

$schema = @{
    'player.json'    = @('moveSpeed', 'moveSpeedY', 'dashDistance', 'dashDuration', 'dashCooldown', 'moveDeadzone', 'maxHealth', 'defense', 'meleeDamage', 'meleeRange', 'skill1Cooldown', 'skill2Cooldown', 'skill2DefenseDuration', 'skill2DefenseBonus', 'skill2ShieldRadius', 'skill2ShieldCenterY', 'skill2ShieldPushSpeed', 'limitAimAngle', 'aimMaxAngle', 'aimFacingDeadzone')
    'input.json'     = @('moveLeft', 'moveRight', 'moveUp', 'moveDown', 'dash', 'dashSecondary', 'melee', 'skill1', 'attack', 'aim')
    'arena.json'     = @('minY', 'maxY')
    'spawn.json'     = @('regionCount', 'initialEnemyRegions', 'followUpExcludedRegions', 'enterDelay', 'nextWaveDelay', 'followUpWaveCount', 'followUpSpawnRadius', 'viewportPaddingX', 'viewportPaddingY', 'meleeMin', 'meleeMax', 'rangedMin', 'rangedMax', 'spawnPaddingX', 'spawnPaddingY', 'minSpawnSpacing', 'playerSafeRadius')
    'ui.json'        = @('aimRingSize', 'aimDotSize', 'panelFadeDuration', 'hudHealthSegments', 'hudHealthSegmentWidth', 'hudHealthSegmentHeight', 'hudHealthSegmentGap', 'hudStaminaBarWidth', 'hudStaminaBarHeight', 'hudKillHoldDuration', 'hudKillIconPunchScale', 'hudKillIconPunchUpDuration', 'hudKillIconPunchDownDuration')
'enemies.json'   = @('hitColor', 'hitFlashDuration', 'deathDelay', 'melee', 'ranged')
    'bullet.json'    = @('speed', 'lifeTime', 'damage', 'normalColor', 'specialColor', 'specialScale', 'enemyColor', 'enemyScale', 'laserSpeed', 'laserLifeTime', 'laserDamage', 'laserSlowFactor', 'laserSlowDuration', 'laserColor', 'laserScaleX', 'laserScaleY')
    'target.json'    = @('maxHealth', 'hitFlashDuration', 'hitColor', 'respawn', 'respawnDelay', 'deathScale')
    'camera.json'    = @('offset', 'smoothTime', 'lockY')
    'effects.json'   = @('muzzleFlash', 'muzzleGlowFlash', 'hitFlash', 'hitGlowFlash', 'hitEffectTint', 'hitEffectDestroyDelay', 'bulletFx', 'playerShadow')
    'animation.json' = @('defaultMix', 'moveTimeScale', 'meleeMoveTimeScale', 'rangedVerticalAimAngle', 'skill1MaxDuration')
    'muzzle.json'    = @('fallbackOffset')
    'assets.json'    = @('spine', 'meleeEnemy', 'rangedEnemy')
}

Write-Host ("内容目录：" + $dataDir)
Write-Host ''

# ---- 1. 文件存在、能解析、字段集合与 schema 一致（缺字段/多字段都会失败）----
$content = @{}
foreach ($fileName in $schema.Keys) {
    $path = Join-Path $dataDir $fileName
    if (-not (Test-Path -LiteralPath $path)) {
        Fail ($fileName + " 不存在")
        continue
    }

    try {
        $json = Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json
    }
    catch {
        Fail ($fileName + " 不是合法 JSON：" + $_.Exception.Message)
        continue
    }

    $content[$fileName] = $json
    $expected = $schema[$fileName]
    $actual = @($json.PSObject.Properties.Name)

    foreach ($key in $expected) {
        if ($actual -notcontains $key) {
            Fail ($fileName + " 缺少字段 " + $key)
        }
    }
    foreach ($key in $actual) {
        if ($expected -notcontains $key) {
            Fail ($fileName + " 有多余字段 " + $key + "（拼写错误？）")
        }
    }
    Pass ($fileName + " 字段集合正确")
}

Write-Host ''

# ---- 2. 逐项数值检查 ----
if ($content.ContainsKey('player.json')) {
    $p = $content['player.json']
    Check-Range 'player.moveSpeed' $p.moveSpeed 0.1 50
    Check-Range 'player.moveSpeedY' $p.moveSpeedY 0.1 50
    Check-Range 'player.dashDistance' $p.dashDistance 0.1 50
    Check-Range 'player.dashDuration' $p.dashDuration 0.01 2
    Check-Range 'player.dashCooldown' $p.dashCooldown 0 10
    Check-Range 'player.moveDeadzone' $p.moveDeadzone 0 0.99
    Check-Range 'player.maxHealth' $p.maxHealth 1 100000
    Check-Range 'player.defense' $p.defense 0 10000
    Check-Range 'player.meleeDamage' $p.meleeDamage 1 100
    Check-Range 'player.meleeRange' $p.meleeRange 0.1 10
    Check-Range 'player.skill1Cooldown' $p.skill1Cooldown 0 600
    Check-Range 'player.skill2Cooldown' $p.skill2Cooldown 0 600
    Check-Range 'player.skill2DefenseDuration' $p.skill2DefenseDuration 0 600
    Check-Range 'player.skill2DefenseBonus' $p.skill2DefenseBonus 0 10000
    Check-Range 'player.skill2ShieldRadius' $p.skill2ShieldRadius 0.1 20
    Check-Range 'player.skill2ShieldCenterY' $p.skill2ShieldCenterY -10 10
    Check-Range 'player.skill2ShieldPushSpeed' $p.skill2ShieldPushSpeed 0.1 20
    if ([double]$p.skill2DefenseDuration -le [double]$p.skill2Cooldown) {
        Pass 'player 2 技能护罩时长不大于冷却时间'
    }
    else {
        Fail 'player 2 技能护罩时长不能大于冷却时间'
    }
    Check-Bool 'player.limitAimAngle' $p.limitAimAngle
    Check-Range 'player.aimMaxAngle' $p.aimMaxAngle 1 89
    Check-Range 'player.aimFacingDeadzone' $p.aimFacingDeadzone 0 5
}

if ($content.ContainsKey('input.json')) {
    $i = $content['input.json']
    Check-Text 'input.moveLeft' $i.moveLeft
    Check-Text 'input.moveRight' $i.moveRight
    Check-Text 'input.moveUp' $i.moveUp
    Check-Text 'input.moveDown' $i.moveDown
    Check-Text 'input.dash' $i.dash
    Check-Text 'input.dashSecondary' $i.dashSecondary
    Check-Text 'input.melee' $i.melee
    Check-Text 'input.skill1' $i.skill1
    Check-Text 'input.attack' $i.attack
    Check-Text 'input.aim' $i.aim
}

if ($content.ContainsKey('ui.json')) {
    $u = $content['ui.json']
    Check-Range 'ui.aimRingSize' $u.aimRingSize 8 256
    Check-Range 'ui.aimDotSize' $u.aimDotSize 2 64
    if ([double]$u.aimDotSize -le [double]$u.aimRingSize) {
        Pass 'ui 准星尺寸有效（中心点不大于外圈）'
    }
    else {
        Fail 'ui 准星尺寸无效：需要 aimDotSize <= aimRingSize'
    }

    Check-Range 'ui.panelFadeDuration' $u.panelFadeDuration 0 2
    Check-Range 'ui.hudHealthSegments' $u.hudHealthSegments 1 20
    Check-Range 'ui.hudHealthSegmentWidth' $u.hudHealthSegmentWidth 8 512
    Check-Range 'ui.hudHealthSegmentHeight' $u.hudHealthSegmentHeight 4 128
    Check-Range 'ui.hudHealthSegmentGap' $u.hudHealthSegmentGap 0 64
    Check-Range 'ui.hudStaminaBarWidth' $u.hudStaminaBarWidth 8 2048
    Check-Range 'ui.hudStaminaBarHeight' $u.hudStaminaBarHeight 2 128
    Check-Range 'ui.hudKillHoldDuration' $u.hudKillHoldDuration 0 10
    Check-Range 'ui.hudKillIconPunchScale' $u.hudKillIconPunchScale 1 3
    Check-Range 'ui.hudKillIconPunchUpDuration' $u.hudKillIconPunchUpDuration 0 1
    Check-Range 'ui.hudKillIconPunchDownDuration' $u.hudKillIconPunchDownDuration 0 1

    $segmentNumber = ToNumber $u.hudHealthSegments
    if ($null -ne $segmentNumber -and $segmentNumber -ne [Math]::Floor($segmentNumber)) {
        Fail ('ui.hudHealthSegments 必须是整数，实际：' + $segmentNumber)
    }
    else {
        Pass 'ui.hudHealthSegments 是整数'
    }
}

if ($content.ContainsKey('arena.json')) {
    $a = $content['arena.json']
    Check-Range 'arena.minY' $a.minY 0 1
    Check-Range 'arena.maxY' $a.maxY 0 1
    if ([double]$a.minY -lt [double]$a.maxY) {
        Pass 'arena 纵向范围有效（minY < maxY）'
    }
    else {
        Fail 'arena 纵向范围无效：需要 minY < maxY'
    }
}

if ($content.ContainsKey('spawn.json')) {
    $s = $content['spawn.json']
    Check-Range 'spawn.regionCount' $s.regionCount 1 100
    Check-Range 'spawn.enterDelay' $s.enterDelay 0 10
    Check-Range 'spawn.nextWaveDelay' $s.nextWaveDelay 0 60
    Check-Range 'spawn.followUpWaveCount' $s.followUpWaveCount 0 20
    Check-Range 'spawn.followUpSpawnRadius' $s.followUpSpawnRadius 0 50
    Check-Range 'spawn.viewportPaddingX' $s.viewportPaddingX 0 10
    Check-Range 'spawn.viewportPaddingY' $s.viewportPaddingY 0 10
    Check-Range 'spawn.meleeMin' $s.meleeMin 0 50
    Check-Range 'spawn.meleeMax' $s.meleeMax 0 50
    Check-Range 'spawn.rangedMin' $s.rangedMin 0 50
    Check-Range 'spawn.rangedMax' $s.rangedMax 0 50
    Check-Range 'spawn.spawnPaddingX' $s.spawnPaddingX 0 10
    Check-Range 'spawn.spawnPaddingY' $s.spawnPaddingY 0 10
    Check-Range 'spawn.minSpawnSpacing' $s.minSpawnSpacing 0 10
    Check-Range 'spawn.playerSafeRadius' $s.playerSafeRadius 0 10

    foreach ($intField in @('regionCount', 'followUpWaveCount', 'meleeMin', 'meleeMax', 'rangedMin', 'rangedMax')) {
        $number = ToNumber $s.$intField
        if ($null -ne $number -and $number -ne [Math]::Floor($number)) {
            Fail ('spawn.' + $intField + ' 必须是整数，实际：' + $number)
        }
        else {
            Pass ('spawn.' + $intField + ' 是整数')
        }
    }

    if ([double]$s.meleeMin -le [double]$s.meleeMax) {
        Pass 'spawn 近战数量范围有效（meleeMin <= meleeMax）'
    }
    else {
        Fail 'spawn 近战数量范围无效：需要 meleeMin <= meleeMax'
    }

    if ([double]$s.rangedMin -le [double]$s.rangedMax) {
        Pass 'spawn 远程数量范围有效（rangedMin <= rangedMax）'
    }
    else {
        Fail 'spawn 远程数量范围无效：需要 rangedMin <= rangedMax'
    }

    if ([double]$s.followUpSpawnRadius -eq 0 -or [double]$s.followUpSpawnRadius -ge [double]$s.playerSafeRadius) {
        Pass 'spawn 追加波玩家周围半径有效（0 表示不限制，否则不小于 playerSafeRadius）'
    }
    else {
        Fail 'spawn 追加波玩家周围半径无效：需要 followUpSpawnRadius 为 0 或不小于 playerSafeRadius'
    }

    $initialRegions = $s.initialEnemyRegions
    if ($initialRegions -isnot [System.Array]) {
        Fail 'spawn.initialEnemyRegions 必须是数组（0 开始的区域下标，没有初始敌人请填 []）'
    }
    else {
        $regionInvalid = $false
        $seenRegions = @{}
        foreach ($region in $initialRegions) {
            $number = ToNumber $region
            if ($null -eq $number -or $number -ne [Math]::Floor($number)) {
                Fail ('spawn.initialEnemyRegions 里的值必须是整数，实际：' + $region)
                $regionInvalid = $true
                continue
            }
            if ($number -lt 0 -or $number -ge [double]$s.regionCount) {
                Fail ('spawn.initialEnemyRegions 下标超出范围 [0, regionCount)：' + $number)
                $regionInvalid = $true
                continue
            }
            $key = [int]$number
            if ($seenRegions.ContainsKey($key)) {
                Fail ('spawn.initialEnemyRegions 出现重复下标：' + $key)
                $regionInvalid = $true
                continue
            }
            $seenRegions[$key] = $true
        }
        if (-not $regionInvalid) {
            if ($initialRegions.Count -eq 0) {
                Pass 'spawn 初始敌人区域有效（空列表：开局没有初始敌人）'
            }
            else {
                Pass ('spawn 初始敌人区域有效（0 开始下标：' + ($initialRegions -join ', ') + '）')
            }
        }
    }

    $excludedRegions = $s.followUpExcludedRegions
    if ($excludedRegions -isnot [System.Array]) {
        Fail 'spawn.followUpExcludedRegions 必须是数组（0 开始的区域下标，不排除请填 []）'
    }
    else {
        $excludedInvalid = $false
        $seenExcluded = @{}
        foreach ($region in $excludedRegions) {
            $number = ToNumber $region
            if ($null -eq $number -or $number -ne [Math]::Floor($number)) {
                Fail ('spawn.followUpExcludedRegions 里的值必须是整数，实际：' + $region)
                $excludedInvalid = $true
                continue
            }
            if ($number -lt 0 -or $number -ge [double]$s.regionCount) {
                Fail ('spawn.followUpExcludedRegions 下标超出范围 [0, regionCount)：' + $number)
                $excludedInvalid = $true
                continue
            }
            $key = [int]$number
            if ($seenExcluded.ContainsKey($key)) {
                Fail ('spawn.followUpExcludedRegions 出现重复下标：' + $key)
                $excludedInvalid = $true
                continue
            }
            $seenExcluded[$key] = $true
        }
        if (-not $excludedInvalid) {
            if ($excludedRegions.Count -eq 0) {
                Pass 'spawn 不追加后续波的区域有效（空列表：所有区域都按 followUpWaveCount 追加）'
            }
            else {
                Pass ('spawn 不追加后续波的区域有效（0 开始下标：' + ($excludedRegions -join ', ') + '）')
            }
        }
    }
}

if ($content.ContainsKey('enemies.json')) {
    $e = $content['enemies.json']
    Check-Range 'enemies.deathDelay' $e.deathDelay 0 5
    Check-Range 'enemies.hitFlashDuration' $e.hitFlashDuration 0 5
    Check-Color 'enemies.hitColor' $e.hitColor

    $meleeFields = @('maxHealth', 'damage', 'patrolSpeed', 'chaseSpeed', 'patrolRange', 'detectRadius', 'loseRadius', 'attackRange', 'hitRadius', 'windupTime', 'lungeSpeed', 'lungeTime', 'cooldown', 'separationRadius', 'separationSpeed')
    Check-FieldSet 'enemies.melee' $e.melee $meleeFields
    $m = $e.melee
    Check-Range 'enemies.melee.maxHealth' $m.maxHealth 1 1000
    Check-Range 'enemies.melee.damage' $m.damage 1 1000
    Check-Range 'enemies.melee.patrolSpeed' $m.patrolSpeed 0.1 50
    Check-Range 'enemies.melee.chaseSpeed' $m.chaseSpeed 0.1 50
    Check-Range 'enemies.melee.patrolRange' $m.patrolRange 0.1 50
    Check-Range 'enemies.melee.detectRadius' $m.detectRadius 0.1 50
    Check-Range 'enemies.melee.loseRadius' $m.loseRadius 0.1 50
    Check-Range 'enemies.melee.attackRange' $m.attackRange 0.1 50
    Check-Range 'enemies.melee.hitRadius' $m.hitRadius 0.1 50
    Check-Range 'enemies.melee.windupTime' $m.windupTime 0 5
    Check-Range 'enemies.melee.lungeSpeed' $m.lungeSpeed 0.1 50
    Check-Range 'enemies.melee.lungeTime' $m.lungeTime 0.01 5
    Check-Range 'enemies.melee.cooldown' $m.cooldown 0 10
    Check-Range 'enemies.melee.separationRadius' $m.separationRadius 0.1 50
    Check-Range 'enemies.melee.separationSpeed' $m.separationSpeed 0.1 50
    if ([double]$m.loseRadius -ge [double]$m.detectRadius) {
        Pass 'enemies.melee 追丢半径不小于发现半径'
    }
    else {
        Fail 'enemies.melee.loseRadius 不能小于 detectRadius'
    }
    if ([double]$m.hitRadius -ge [double]$m.attackRange) {
        Pass 'enemies.melee 命中半径不小于攻击距离'
    }
    else {
        Fail 'enemies.melee.hitRadius 不能小于 attackRange'
    }

    $rangedFields = @('maxHealth', 'damage', 'detectRadius', 'aimTime', 'fireCooldown', 'shotsPerAttack', 'shotInterval', 'bulletSpeed')
    Check-FieldSet 'enemies.ranged' $e.ranged $rangedFields
    $r = $e.ranged
    Check-Range 'enemies.ranged.maxHealth' $r.maxHealth 1 1000
    Check-Range 'enemies.ranged.damage' $r.damage 1 1000
    Check-Range 'enemies.ranged.detectRadius' $r.detectRadius 0.1 50
    Check-Range 'enemies.ranged.aimTime' $r.aimTime 0 5
    Check-Range 'enemies.ranged.fireCooldown' $r.fireCooldown 0 10
    Check-Range 'enemies.ranged.shotsPerAttack' $r.shotsPerAttack 1 20
    Check-Range 'enemies.ranged.shotInterval' $r.shotInterval 0.01 5
    Check-Range 'enemies.ranged.bulletSpeed' $r.bulletSpeed 0.1 100
}

if ($content.ContainsKey('bullet.json')) {
    $b = $content['bullet.json']
    Check-Range 'bullet.speed' $b.speed 0.1 100
    Check-Range 'bullet.lifeTime' $b.lifeTime 0.01 20
    Check-Range 'bullet.damage' $b.damage 1 100
    Check-Range 'bullet.specialScale' $b.specialScale 0.1 10
    Check-Range 'bullet.enemyScale' $b.enemyScale 0.1 10
    Check-Color 'bullet.normalColor' $b.normalColor
    Check-Color 'bullet.specialColor' $b.specialColor
    Check-Color 'bullet.enemyColor' $b.enemyColor
    Check-Range 'bullet.laserSpeed' $b.laserSpeed 0.1 100
    Check-Range 'bullet.laserLifeTime' $b.laserLifeTime 0.1 20
    Check-Range 'bullet.laserDamage' $b.laserDamage 1 100
    Check-Range 'bullet.laserSlowFactor' $b.laserSlowFactor 0.05 1
    Check-Range 'bullet.laserSlowDuration' $b.laserSlowDuration 0.1 30
    Check-Color 'bullet.laserColor' $b.laserColor
    Check-Range 'bullet.laserScaleX' $b.laserScaleX 0.5 20
    Check-Range 'bullet.laserScaleY' $b.laserScaleY 0.1 10
}

if ($content.ContainsKey('target.json')) {
    $t = $content['target.json']
    Check-Range 'target.maxHealth' $t.maxHealth 1 1000
    Check-Range 'target.hitFlashDuration' $t.hitFlashDuration 0 5
    Check-Range 'target.respawnDelay' $t.respawnDelay 0 60
    Check-Range 'target.deathScale' $t.deathScale 0.01 10
    Check-Bool 'target.respawn' $t.respawn
    Check-Color 'target.hitColor' $t.hitColor
}

if ($content.ContainsKey('camera.json')) {
    $c = $content['camera.json']
    Check-Range 'camera.smoothTime' $c.smoothTime 0 5
    Check-Bool 'camera.lockY' $c.lockY
    if ($null -ne $c.offset) {
        Check-Range 'camera.offset.x' $c.offset.x -100 100
        Check-Range 'camera.offset.y' $c.offset.y -100 100
        Check-Range 'camera.offset.z' $c.offset.z -100 -0.01
    }
    else {
        Fail 'camera.offset 缺失'
    }
}

if ($content.ContainsKey('effects.json')) {
    $e = $content['effects.json']
    Check-Flash 'effects.muzzleFlash' $e.muzzleFlash
    Check-Flash 'effects.muzzleGlowFlash' $e.muzzleGlowFlash
    Check-Flash 'effects.hitFlash' $e.hitFlash
    Check-Flash 'effects.hitGlowFlash' $e.hitGlowFlash
    Check-Range 'effects.hitEffectDestroyDelay' $e.hitEffectDestroyDelay 0 5
    Check-Color 'effects.hitEffectTint' $e.hitEffectTint

    if ($null -eq $e.bulletFx) {
        Fail 'effects.bulletFx 缺失'
    }
    else {
        Check-Vec3 'effects.bulletFx.glowScale' $e.bulletFx.glowScale 0.01 20
        Check-Vec3 'effects.bulletFx.trailScale' $e.bulletFx.trailScale 0.01 20
        Check-Vec3 'effects.bulletFx.trailOffset' $e.bulletFx.trailOffset -10 10
        Check-Vec3 'effects.bulletFx.enemyGlowScale' $e.bulletFx.enemyGlowScale 0.01 20
        Check-Range 'effects.bulletFx.glowAlpha' $e.bulletFx.glowAlpha 0 1
        Check-Range 'effects.bulletFx.trailAlpha' $e.bulletFx.trailAlpha 0 1
        Check-Range 'effects.bulletFx.enemyGlowAlpha' $e.bulletFx.enemyGlowAlpha 0 1
        Check-Range 'effects.bulletFx.enemyTrailAlpha' $e.bulletFx.enemyTrailAlpha 0 1
    }

    if ($null -eq $e.playerShadow) {
        Fail 'effects.playerShadow 缺失'
    }
    else {
        Check-Color 'effects.playerShadow.color' $e.playerShadow.color
        Check-Vec3 'effects.playerShadow.scale' $e.playerShadow.scale 0.01 20
    }
}

if ($content.ContainsKey('animation.json')) {
    $a = $content['animation.json']
    Check-Range 'animation.defaultMix' $a.defaultMix 0 2
    Check-Range 'animation.moveTimeScale' $a.moveTimeScale 0.1 4
    Check-Range 'animation.meleeMoveTimeScale' $a.meleeMoveTimeScale 0.1 4
    Check-Range 'animation.rangedVerticalAimAngle' $a.rangedVerticalAimAngle 0 90
    Check-Range 'animation.skill1MaxDuration' $a.skill1MaxDuration 0.1 5
}

if ($content.ContainsKey('muzzle.json')) {
    $m = $content['muzzle.json']
    if ($null -ne $m.fallbackOffset) {
        Check-Range 'muzzle.fallbackOffset.x' $m.fallbackOffset.x -10 10
        Check-Range 'muzzle.fallbackOffset.y' $m.fallbackOffset.y -10 10
        Check-Range 'muzzle.fallbackOffset.z' $m.fallbackOffset.z -10 10
    }
    else {
        Fail 'muzzle.fallbackOffset 缺失'
    }
}

# ---- 资源 key 登记表：动画名/骨骼名必须齐全且非空 ----
if ($content.ContainsKey('assets.json')) {
    $assetTuning = $content['assets.json']
    if ($null -eq $assetTuning.spine) {
        Fail 'assets.spine 缺失'
    }
    else {
        Check-Text 'assets.spine.muzzleBone' $assetTuning.spine.muzzleBone
        Check-Text 'assets.spine.aimBone' $assetTuning.spine.aimBone

        $animations = $assetTuning.spine.animations
        if ($null -eq $animations) {
            Fail 'assets.spine.animations 缺失'
        }
        else {
            $expectedAnimations = @('idle', 'move', 'attackBegin', 'attackLoop', 'attackEnd', 'attackEvent', 'die', 'start', 'skill01', 'skill02')
            $actualAnimations = @($animations.PSObject.Properties.Name)
            $animationSchemaOk = $true

            foreach ($key in $expectedAnimations) {
                if ($actualAnimations -notcontains $key) {
                    Fail ('assets.spine.animations 缺少字段 ' + $key)
                    $animationSchemaOk = $false
                }
            }
            foreach ($key in $actualAnimations) {
                if ($expectedAnimations -notcontains $key) {
                    Fail ('assets.spine.animations 有多余字段 ' + $key + '（拼写错误？）')
                    $animationSchemaOk = $false
                }
            }
            if ($animationSchemaOk) {
                Pass 'assets.spine.animations 字段集合正确'
            }

            foreach ($key in $expectedAnimations) {
                if ($actualAnimations -contains $key) {
                    Check-Text ('assets.spine.animations.' + $key) $animations.$key
                }
            }
        }
    }

    if ($null -eq $assetTuning.meleeEnemy) {
        Fail 'assets.meleeEnemy 缺失'
    }
    else {
        Check-Text 'assets.meleeEnemy.prefab' $assetTuning.meleeEnemy.prefab

        $meleeAnimations = $assetTuning.meleeEnemy.animations
        if ($null -eq $meleeAnimations) {
            Fail 'assets.meleeEnemy.animations 缺失'
        }
        else {
            $expectedMeleeAnimations = @('idle', 'move', 'attack', 'die', 'revive')
            $actualMeleeAnimations = @($meleeAnimations.PSObject.Properties.Name)
            $meleeSchemaOk = $true

            foreach ($key in $expectedMeleeAnimations) {
                if ($actualMeleeAnimations -notcontains $key) {
                    Fail ('assets.meleeEnemy.animations 缺少字段 ' + $key)
                    $meleeSchemaOk = $false
                }
            }
            foreach ($key in $actualMeleeAnimations) {
                if ($expectedMeleeAnimations -notcontains $key) {
                    Fail ('assets.meleeEnemy.animations 有多余字段 ' + $key + '（拼写错误？）')
                    $meleeSchemaOk = $false
                }
            }
            if ($meleeSchemaOk) {
                Pass 'assets.meleeEnemy.animations 字段集合正确'
            }

            foreach ($key in $expectedMeleeAnimations) {
                if ($actualMeleeAnimations -contains $key) {
                    Check-Text ('assets.meleeEnemy.animations.' + $key) $meleeAnimations.$key
                }
            }
        }
    }

    if ($null -eq $assetTuning.rangedEnemy) {
        Fail 'assets.rangedEnemy 缺失'
    }
    else {
        Check-Text 'assets.rangedEnemy.prefab' $assetTuning.rangedEnemy.prefab
        Check-Text 'assets.rangedEnemy.muzzleBone' $assetTuning.rangedEnemy.muzzleBone

        $rangedAnimations = $assetTuning.rangedEnemy.animations
        if ($null -eq $rangedAnimations) {
            Fail 'assets.rangedEnemy.animations 缺失'
        }
        else {
            $expectedRangedAnimations = @('idle', 'shootUp', 'shootSide', 'shootDown', 'die', 'revive')
            $actualRangedAnimations = @($rangedAnimations.PSObject.Properties.Name)
            $rangedSchemaOk = $true

            foreach ($key in $expectedRangedAnimations) {
                if ($actualRangedAnimations -notcontains $key) {
                    Fail ('assets.rangedEnemy.animations 缺少字段 ' + $key)
                    $rangedSchemaOk = $false
                }
            }
            foreach ($key in $actualRangedAnimations) {
                if ($expectedRangedAnimations -notcontains $key) {
                    Fail ('assets.rangedEnemy.animations 有多余字段 ' + $key + '（拼写错误？）')
                    $rangedSchemaOk = $false
                }
            }
            if ($rangedSchemaOk) {
                Pass 'assets.rangedEnemy.animations 字段集合正确'
            }

            foreach ($key in $expectedRangedAnimations) {
                if ($actualRangedAnimations -contains $key) {
                    Check-Text ('assets.rangedEnemy.animations.' + $key) $rangedAnimations.$key
                }
            }
        }
    }
}

# ---- 敌人预制体必须真的存在于 Resources 下（刷怪走 Resources.Load）----
if ($content.ContainsKey('assets.json')) {
    $assetTuning = $content['assets.json']
    foreach ($pair in @(
            @{ Key = 'meleeEnemy'; Label = 'assets.meleeEnemy.prefab' },
            @{ Key = 'rangedEnemy'; Label = 'assets.rangedEnemy.prefab' })) {
        $node = $assetTuning.($pair.Key)
        if ($null -eq $node -or [string]::IsNullOrWhiteSpace([string]$node.prefab)) {
            continue
        }

        $prefabPath = Join-Path $root ('Assets\Resources\' + ([string]$node.prefab) + '.prefab')
        if (Test-Path -LiteralPath $prefabPath) {
            Pass ($pair.Label + ' 对应预制体存在：' + $node.prefab)
        }
        else {
            Fail ($pair.Label + ' 指向的预制体不存在：Assets/Resources/' + $node.prefab + '.prefab')
        }
    }
}

# ---- 3. 文案表 ----
$csvPath = Join-Path $root 'Assets\Resources\Content\i18n\ui.csv'
if (-not (Test-Path -LiteralPath $csvPath)) {
    Fail 'i18n/ui.csv 不存在'
}
else {
    $header = (Get-Content -LiteralPath $csvPath -Encoding UTF8 -TotalCount 1)
    if ($header -ne 'key,zh,en') {
        Fail ('i18n/ui.csv 表头应为 key,zh,en，实际：' + $header)
    }
    else {
        Pass 'i18n/ui.csv 表头正确'
    }
}

Write-Host ''
if ($script:failCount -gt 0) {
    Write-Host ("结果：FAIL（" + $script:failCount + " 项不通过）") -ForegroundColor Red
    exit 1
}

Write-Host '结果：PASS（内容表全部通过）' -ForegroundColor Green
exit 0
