<#
Unity MCP bridge CLI for the MidnightMuseum project (bridges to the in-editor
package com.yys.unity-mcp-bridge, default http://127.0.0.1:8765).

Usage
  unity.ps1 health                        Show /health of the bridge bound to this project
  unity.ps1 list                          Print the command catalog
  unity.ps1 <command> [paramsJson]        Call a bridge command, e.g. unity.ps1 scene.getActive
  unity.ps1 call <command> [paramsJson]   Same as above
  unity.ps1 raw <url>                     GET any URL on the bridge (e.g. /health)

Options
  -Project <path>   Unity project root (default: $env:UNITY_MCP_PROJECT or two folders above this script)
  -Port <int>       Force the bridge port (default: auto-discover 8765-8775 and match projectPath)
  -Compact          Print raw compact JSON instead of indented JSON

Exit codes
  0  success
  2  bridge returned ok=false (error printed to stderr, details included)
  3  bridge unreachable or bound to another project
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)][string]$Command = 'health',
    [Parameter(Position = 1)][string]$ParamsJson = '',
    [Parameter(Position = 2)][string]$Extra = '',
    [string]$Project = '',
    [int]$Port = 0,
    [switch]$Compact
)

$ErrorActionPreference = 'Stop'
try { [Console]::OutputEncoding = [Text.Encoding]::UTF8 } catch {}

if ($Command -eq 'call') {
    $Command = $ParamsJson
    $ParamsJson = $Extra
}

$CATALOG = @'
RESOURCES / BRIDGE
  project.getInfo                      -> unityVersion, projectPath, productName, isCompiling, isPlaying
  bridge.getConfig                     -> permission switches in effect
  bridge.getLogPath                    -> { logPath }
  asset.refresh            {}          -> AssetDatabase.Refresh()

SCENE
  scene.getActive                      -> { name, path, isDirty, isLoaded, rootCount }
  scene.getDirty                       -> { isDirty, path, name }
  scene.save                           save active scene (fails if never saved; use scene.saveAs)
  scene.saveAs   { path:"Assets/..*.unity", overwrite?:false }        [allowAssetWrite]
  scene.new      { setup?:"DefaultGameObjects"|"EmptyScene", mode?:"Single"|"Additive", discardUnsaved?:false }
  scene.open     { path:"Assets/..*.unity", mode?:"Single"|"Additive", discardUnsaved?:false }

HIERARCHY / GAMEOBJECT  (target = { path:"Parent/Child" } or { instanceId:int })
  hierarchy.list { recursive?:true, maxDepth?:0(all), limit?:0(all), rootPath?:string, rootInstanceId?:int }
                 -> { objects:[...], truncated }
  gameObject.find     { path | instanceId }
  gameObject.create   { name?, primitiveType?:"Cube|Sphere|Capsule|Cylinder|Plane|Quad", parentPath?, parentInstanceId? }
  gameObject.rename   { path | instanceId, name:"NewName" }
  gameObject.delete   { path | instanceId }                              [allowSceneDelete]

TRANSFORM
  transform.get  { path | instanceId }
  transform.set  { path | instanceId, position?|localPosition?|rotation?|localRotation?|scale?: {x,y,z} }
                 (rotation/localRotation are euler degrees; only provided fields change)

COMPONENTS
  component.list        { path | instanceId } -> { components:[{instanceId,typeName,fullTypeName,assemblyName}] }
  component.add         { path | instanceId, typeName:"Rigidbody" | "MyNamespace.MyScript" }
  component.remove      { path | instanceId, typeName }                  [allowSceneDelete]
  component.get         { path | instanceId, typeName }
  component.getProperty { path | instanceId, typeName, propertyPath:"m_LocalPosition.x" }
  component.setProperty { path | instanceId, typeName, propertyPath, value:any, objectReferenceAssetPath?:string }
                 value shapes: number | bool | string | {r,g,b[,a]} | {x,y[,z]} | enum name string or int index
                 on PROPERTY_NOT_FOUND, error.details.availableProperties lists valid paths

SCRIPTS  (script.create writes the file and triggers a Unity domain reload -> bridge restarts in ~1-3s)
  script.create  { assetPath:"Assets/Scripts/Foo.cs", content?:"<full C# source>", className?, overwrite?:false }  [allowScriptWrite]
  script.attach  { path | instanceId, typeName }   waits for compilation (compileTimeoutMs, default 20000, max 30000)

ASSETS
  asset.find          { filter:"t:Material door", folders?:["Assets/Sub"], offset?:0, limit?:0 } -> { assets:[{path,guid,name,typeName}], totalCount, truncated }
  asset.load          { assetPath }
  asset.createFolder  { parentPath?:"Assets", name:"NewFolder" }        [allowAssetWrite]
  asset.delete        { assetPath }                                      [allowAssetDelete]

PREFAB / MATERIAL
  prefab.create      { path | instanceId, assetPath:"Assets/..*.prefab", overwrite?:false }  [allowAssetWrite]
  prefab.instantiate { assetPath:"Assets/..*.prefab", parentPath?, parentInstanceId? }
  prefab.apply       { path | instanceId }                               [allowAssetWrite]
  material.setProperty { assetPath? | (path|instanceId + materialIndex?:0),
                         color?:{r,g,b,a}, colorProperty?:"_BaseColor",
                         floatProperties?:{"_Metallic":0.2}, textureAssetPath?, textureProperty?:"_BaseMap" }   [allowAssetWrite]
                 (edits sharedMaterial; all renderers using it are affected)

UI
  ui.create { type:"Canvas|Button|Text|Image|Panel", name?, text?:"Button", parentPath?, parentInstanceId? }

CONSOLE / VIEWPORT / MODE / PHYSICS
  console.getLogs { count?:50, types?:["Error","Warning","Log"], clearAfterRead?:false } -> { logs:[{type,message,stackTrace,timestamp}], totalCount }
  console.clear   {}
  viewport.screenshot { target?:"SceneView"|"GameView"|"MainCamera", width?:1280(max 3840), height?:720(max 2160), includeBase64?:false }
                 -> { filePath:".../Library/UnityMcp/Screenshots/screenshot_*.png", captureMode, includesOverlayUI, includesGizmos }
  editor.playMode { action?:"getState"|"play"|"stop"|"pause"|"unpause"|"step" } -> { isPlaying, isPaused, isCompiling, isUpdating }
  physics.bounds  { path | instanceId, includeInactive?:false } -> { hasBounds, center, size, extents, min, max }
  physics.raycast { origin:{x,y,z}, direction:{x,y,z}, maxDistance?:1000, layerMask?:int, queryTriggers?:false }

NOTES
  - ParamsJson must be a JSON object; omit it (or pass '{}') for commands without parameters.
  - Writing commands are gated by switches in Unity menu Tools > Unity MCP (all ON by default).
  - Bridge rejects requests with an Origin header and non-loopback Host; this CLI is loopback only.
'@

# ---------- helpers ----------
function Get-BridgeHealth {
    param([int]$p)
    try {
        $r = Invoke-WebRequest -Uri ("http://127.0.0.1:{0}/health" -f $p) -UseBasicParsing -TimeoutSec 2
        if ($r.StatusCode -eq 200 -and $r.Content) {
            return ($r.Content | ConvertFrom-Json)
        }
    } catch { }
    return $null
}

function Resolve-Bridge {
    param([string]$proj, [int]$forcedPort)
    $norm = $proj.Replace('\', '/').TrimEnd('/')
    if ($forcedPort -gt 0) {
        $h = Get-BridgeHealth $forcedPort
        if ($h -and $h.ok) { return @{ port = $forcedPort; health = $h } }
        Write-Host ("ERROR: no Unity MCP bridge answering on port {0}. Open the project in Unity and check Tools > Unity MCP." -f $forcedPort)
        exit 3
    }
    $others = @()
    for ($p = 8765; $p -le 8775; $p++) {
        $h = Get-BridgeHealth $p
        if ($h -and $h.ok) {
            $hp = ([string]$h.projectPath).Replace('\', '/').TrimEnd('/')
            if ($hp -ieq $norm) { return @{ port = $p; health = $h } }
            $others += ("{0} -> {1}" -f $p, $hp)
        }
    }
    if ($others.Count -gt 0) {
        Write-Host ("ERROR: no bridge for project '{0}'. Bridges found on other projects: {1}" -f $norm, ($others -join '; '))
    } else {
        Write-Host ("ERROR: no Unity MCP bridge listening on 8765-8775. Open '{0}' in Unity Editor (bridge starts automatically), or check Tools > Unity MCP window." -f $norm)
    }
    exit 3
}

function Read-BridgeToken {
    param([string]$proj)
    $tp = Join-Path $proj 'Library\UnityMcp\bridge.token'
    if (-not (Test-Path -LiteralPath $tp)) { return $null }
    $fs = [System.IO.File]::Open($tp, 'Open', 'Read', 'ReadWrite')
    try {
        $sr = New-Object System.IO.StreamReader($fs)
        $t = $sr.ReadToEnd().Trim()
        $sr.Close()
    } finally { $fs.Close() }
    return $t
}

function Expand-JsonUnicode {
    param([string]$s)
    return [regex]::Replace($s, '\\u([0-9a-fA-F]{4})', {
            param($m)
            [string][char][Convert]::ToInt32($m.Groups[1].Value, 16)
        })
}

function Write-JsonValue {
    param($value, [string]$indent = '')
    if ($null -eq $value) { return }
    $text = ($value | ConvertTo-Json -Depth 30)
    if (-not $Compact) { $text = Expand-JsonUnicode $text }
    Write-Output $text
}

# ---------- main ----------
if ([string]::IsNullOrWhiteSpace($Project)) {
    if ($env:UNITY_MCP_PROJECT) { $Project = $env:UNITY_MCP_PROJECT }
    else { $Project = Split-Path -Parent (Split-Path -Parent $PSScriptRoot) }
}
$Project = [System.IO.Path]::GetFullPath($Project)

$bridge = Resolve-Bridge -proj $Project -forcedPort $Port

if ($Command -eq 'health') {
    Write-JsonValue $bridge.health
    exit 0
}
if ($Command -eq 'list') {
    Write-Output $CATALOG
    exit 0
}
if ($Command -eq 'raw') {
    try {
        $r = Invoke-WebRequest -Uri ("http://127.0.0.1:{0}{1}" -f $bridge.port, $ParamsJson) -UseBasicParsing -TimeoutSec 10
        Write-Output $r.Content
        exit 0
    } catch { Write-Host ("ERROR: GET {0} failed: {1}" -f $ParamsJson, $_.Exception.Message); exit 3 }
}

$paramsObj = @{}
if (-not [string]::IsNullOrWhiteSpace($ParamsJson)) {
    try { $parsed = $ParamsJson | ConvertFrom-Json } catch { Write-Host ("ERROR: params is not valid JSON: {0}" -f $_.Exception.Message); exit 3 }
    if ($parsed -is [System.Management.Automation.PSCustomObject]) {
        $paramsObj = $parsed
    } elseif ($null -ne $parsed) {
        Write-Host 'ERROR: params must be a JSON object like {"name":"Cube"}'; exit 3
    }
}

$payload = @{ command = $Command; params = $paramsObj } | ConvertTo-Json -Depth 30 -Compress
$bytes = [System.Text.Encoding]::UTF8.GetBytes($payload)
$token = Read-BridgeToken -proj $Project
$headers = @{}
if ($token) { $headers['X-Unity-Mcp-Token'] = $token }

$resp = $null
for ($attempt = 1; $attempt -le 2; $attempt++) {
    try {
        $resp = Invoke-WebRequest -Uri ("http://127.0.0.1:{0}/command" -f $bridge.port) -Method Post -ContentType 'application/json' -Headers $headers -Body $bytes -UseBasicParsing -TimeoutSec 180
        break
    } catch {
        if ($attempt -lt 2) { Start-Sleep -Milliseconds 800 } else {
            Write-Host ("ERROR: request to bridge failed: {0}" -f $_.Exception.Message)
            exit 3
        }
    }
}

$obj = $null
try { $obj = $resp.Content | ConvertFrom-Json } catch { Write-Host ("ERROR: bridge returned non-JSON: {0}" -f $resp.Content); exit 3 }

if ($obj.ok) {
    if ($Compact) { Write-Output $resp.Content } else { Write-JsonValue $obj.result }
    exit 0
}

$err = $obj.error
$code = if ($err.code) { $err.code } else { 'UNKNOWN' }
$msg = if ($err.message) { $err.message } else { 'unknown error' }
[Console]::Error.WriteLine(("ERROR {0}: {1}" -f $code, $msg))
if ($err.details) { [Console]::Error.WriteLine((Expand-JsonUnicode ($err.details | ConvertTo-Json -Depth 20))) }
exit 2