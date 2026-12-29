# 《午夜跑路博物馆》BotW 风格 NPR 卡通渲染落地方案 v1

> 制定日期：2026-12-29
> 实测环境：`C:\Users\Administrator\Desktop\MidnightMuseum-main`
> Unity **2022.3.15f1c1**（团结引擎 c1 构建）｜URP **14.0.9**｜Forward（`ForwardRenderer.asset`，m_RenderingMode=0）
> 现状核对：HDR 开；High 档 MSAA 2x、主光阴影 2048/2 级联/50m、附加光 PerPixel 每物体 8 盏；`m_RendererFeatures: []`（空）；`MuseumNightVolumeProfile.asset` 只有 3 个空组件占位；Color Grading Mode = LDR。
> 项目特性（方案据此裁剪）：
> - 第一人称夜间博物馆逃生；**全部资产为自制纯色低模、无贴图**（6 核心展品 + 20 装饰展品 + 9 展陈道具）。
> - `NightLightingController`：拉总闸 1 秒内暖灯全灭 → 冷月光 + 应急绿；灯泡自发光用 **MaterialPropertyBlock 改 `_EmissionColor`**，不污染共享材质。
> - 场景灯多：中庭 3 点光 + 左右厅各 4 + 后台 2 + 应急 3 + 射灯柱，**必须限制角色受光数量**。
> - **本项目没有植被**。原提示词的"植被适配"槽位改为：墙面/地面/黄铜/自发光玻璃天窗的场景适配。
> - 无角色人物模型："角色与动态物体" = 6 件可收集展品（ExhibitPickup 拾取动画）+ 可动门板/电闸把手。

---

## A. 视觉目标拆解与优先级

| 优先级 | 目标 | 落地手段 | 对应章节 |
|---|---|---|---|
| P0 | 2~3 阶柔和赛璐璐色带，明暗交界窄幅 smoothstep 柔化 | 角色 Shader Graph 主模块 | B-2 |
| P0 | 阴影不死黑：Shadows Floor 抬底 + 混环境色 | Remap 抬底 + Baked GI（SH 探针）混色 | B-2 |
| P0 | 极细屏幕空间描边（1.5~2.5px），远景淡化消失 | Depth+Normal Renderer Feature | D-2 |
| P0 | 受光面边缘光：面向主光轮廓亮、视线转向光源衰减 | Rim 模块（三段掩码相乘） | B-5 |
| P1 | 高光分材质：A 笔触 / B 噪点斑块 + 中调色带 | Specular 双模式 + Keyword | B-3/B-4 |
| P1 | 全局油画感（Kuwahara）+ 二分色块 + 阴影偏色 | 后处理链，不进角色 Shader | D-3/D-4 |
| P1 | 夜馆兼容：断电过渡、应急绿、灯泡 MPB 不破坏 | 属性名兼容 + 回归验收 | E/G |
| P2 | 场景（墙/地/黄铜）简化变体 + 三档画质降级 | MM_ToonScene 变体 + 质量分级 | E/F |

**风格基调修正（夜馆 ≠ 旷野之息白天）**：BotW 原版是高明度户外；本项目是暗环境室内。因此默认值整体调整为——Shadows Floor 偏高（0.32 起步）、环境色偏冷蓝（对齐断电色 `#24324A`）、描边用深暖褐 `#2A2320` 而非纯黑、Bloom 保留灯泡/应急绿的点状辉光。色带亮部不要压太狠，否则夜馆里展品读不出来。

### 开源参考与可借鉴点

| 仓库 | 借鉴什么 | 不照搬什么 |
|---|---|---|
| `ciro-unity/BotW-ToonShader` | 三段式光照分解（色带 / 高光 / 边缘光独立掩码再合成）、Shadows Floor 抬底思路、"面向光才有 rim"的掩码逻辑 | 它是 shader 代码实现且面向白天户外；本项目按 Shader Graph 重建，参数默认值按夜馆重调 |
| `Clayrok/zelda-botw-toon-shader` | 笔触高光（条带纹理调制 specular）与噪点斑块高光的分材质做法、Extra Band 中调色带 | 其贴图资源不引入（本项目坚持无贴图，条带/噪点用程序化节点生成） |
| `luozesheng/CelLookPostProcess` | Kuwahara 油画化后处理、二分色块（posterize）、阴影偏色的全屏实现思路与参数组织 | 管线版本按 URP 14 RTHandle/Blitter API 重写挂接方式（见 D 节代码） |

---

## B. Shader Graph 节点结构（MM_ToonCharacter）

### B-0 工程设置与唯一的 HLSL 例外（必须先读）

- 新建 `Assets/Rendering/Toon/Shaders/MM_ToonCharacter.shadergraph`：Target = **Universal / Lit**；Surface = Opaque；**Receive Shadows 勾选**（这会生成 `MAIN_LIGHT_CALCULATE_SHADOWS` 关键字）；Graph Settings 里 Cast Shadows 开。
- **工程现实**：URP 14 的 Shader Graph 没有"主光阴影衰减"和"逐盏附加光"的现成节点（Lit Target 的默认光照走 PBR，不能拆出色带）。全行业通行做法（上面两个 BotW 仓库同样如此）是放一个 **Custom Function 桥接文件**，把 URP 光照数据递进图里。**全项目只写这一个 `.hlsl`，美术此后只连节点、调参数，永不碰代码。** 桥接文件如下，存 `Assets/Rendering/Toon/Shaders/ToonLightBridge.hlsl`：

```hlsl
#ifndef TOON_LIGHT_BRIDGE_INCLUDED
#define TOON_LIGHT_BRIDGE_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// 主光实时阴影衰减（SG 里 Receive Shadows 必须勾选）
void MainLightShadow_float(float3 worldPos, out float attenuation)
{
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    Light mainLight = GetMainLight(TransformWorldToShadowCoord(worldPos));
    attenuation = mainLight.shadowAttenuation;
#else
    attenuation = 1.0;
#endif
}

// 只取"对该物体最亮"的 1 盏附加光（URP 逐物体光表已按贡献排序，遍历取最大）
void StrongestAdditionalLight_float(float3 worldPos, out float3 lightColor,
                                    out float3 lightDir, out float attenuation)
{
    lightColor = float3(0,0,0); lightDir = float3(0,1,0); attenuation = 0;
#if defined(_ADDITIONAL_LIGHTS)
    uint count = GetAdditionalLightsCount();
    float best = 0;
    for (uint i = 0u; i < count; ++i)
    {
        Light l = GetAdditionalLight(i, worldPos);
        float score = dot(l.color, float3(0.299, 0.587, 0.114)) * l.distanceAttenuation * l.shadowAttenuation;
        if (score > best)
        {
            best = score;
            lightColor = l.color;
            lightDir = l.direction;
            attenuation = l.distanceAttenuation * l.shadowAttenuation;
        }
    }
#endif
}
#endif
```

Custom Function 节点设置：Type=File，Source=`ToonLightBridge.hlsl`。`MainLightShadow_float`：In `WorldPos(Vector3)`，Out `Attenuation(Float)`。`StrongestAdditionalLight_float`：In `WorldPos(Vector3)`，Out `LightColor(Vector3)`、`LightDir(Vector3)`、`Attenuation(Float)`。

- **兼容性硬约束**：主色属性必须命名 **`_BaseColor`**、自发光必须命名 **`_EmissionColor`** 并接到 Fragment 的 Emission 口——`NightLightingController` 的 MPB 按这两个名字写值，改名 = 断电演出失效。

### B-1 基础数据模块（SubGraph：SG_ToonInputs）

```
Normal Vector(World) ─┬─→ N
View Direction(World) ─→ V          （SG 的 View Direction 是"片元→相机"）
Main Light Direction  ─→ L          （SG 内置节点，指向光源）
Position(World) ──────→ MainLightShadow_float.WorldPos → shadowAtten
Position(World) ──────→ StrongestAdditionalLight_float → addColor / addDir / addAtten
Baked GI（Normal=世界法线）→ ambientSH   // 光照探针间接光，代替 Lightmap
```

### B-2 柔和色带 + Shadows Floor（SubGraph：SG_ToonBands）—— 核心

```
halfLambert = saturate(dot(N, L) * 0.5 + 0.5)
lit = halfLambert * shadowAtten                       // 实时阴影直接压暗色带输入

// 亮/暗交界（窄幅 smoothstep，禁止 step）
band1 = Smoothstep(ToonCutoff - BandSoftness, ToonCutoff + BandSoftness, lit)

// 3 阶模式：中调带 = 第二条 smoothstep，位置由 ExtraBandThickness 下移
cutoffMid = ToonCutoff - ExtraBandThickness
band2 = Smoothstep(cutoffMid - BandSoftness, cutoffMid + BandSoftness, lit)
bandRaw = Keyword(_BANDS3) ? (band1 * 0.5 + band2 * 0.5) : band1   // Branch 节点

// Shadows Floor：把 0..1 抬到 Floor..1，最暗部永远 ≥ BaseColor*Floor
band = Remap(bandRaw, (0,1), (ShadowsFloor, 1))

// 阴影区混环境色（探针 SH），杜绝死黑同时有冷暖倾向
shadowTinted = BaseColor * lerp(ShadowTintColor, ambientSH.normalized, AmbientMix)
color = lerp(shadowTinted, BaseColor * MainLightTint, band)
```

节点要点：`_BANDS3` 用 **Keyword（Boolean, Shader Feature）**，2 阶时中调分支被剥离，不白算。`ambientSH.normalized` = `Normalize(Saturate(ambientSH))`，防止探针过亮把颜色顶爆；探针全黑时回退 `ShadowTintColor`（用 `Length(ambientSH) > 0.01` 的 Branch）。

### B-3 高光模式 A：笔触高光（皮肤/布料/哑光漆面）

```
H = Normalize(L + V)
specBase = pow(saturate(dot(N, H)), SpecularPower)
specMask = Smoothstep(SpecCutoff - 0.05, SpecCutoff + 0.05, specBase * shadowAtten)

// 程序化笔触条带（无贴图）：物体空间坐标旋转 Angle 后取正弦条纹
p = Position(Object).xz 旋转(StrokesAngle)      // Rotate About Axis / 2D 旋转矩阵均可
stroke = sin((p.x + p.y) / StrokesSize * 6.2831)
strokeMask = Smoothstep(0.1, 0.5, stroke)        // 条带边缘也柔化
strokeNoise = GradientNoise(p / StrokesSize * 0.7) // 打破均匀条纹 → 手绘感
specA = specMask * strokeMask * lerp(0.7, 1.0, strokeNoise)
colorA = SpecularColor * specA * SpecularStrength
```

### B-4 高光模式 B：噪点斑块高光 + 中调色带（头发/金属/亮漆）

```
specMask 同 B-3
patch = GradientNoise(Position(Object) / SpecularNoiseSize)
specB = specMask * Smoothstep(0.45, 0.6, patch)          // 斑块状而非连续
// 中调色带：在高光与暗部之间额外垫一层半亮色
midBand = Smoothstep(SpecCutoff - ExtraBandThickness - 0.05,
                     SpecCutoff - ExtraBandThickness + 0.05, specBase * shadowAtten)
colorB = SpecularColor * (specB * SpecularStrength + midBand * SpecularStrength * 0.35)
```

A/B 用 **Keyword `_SPECMODE_B`** 切换（Enum Keyword：SpecMode = Brush / Patch），两分支互斥编译。

### B-5 受光面边缘光（SubGraph：SG_ToonRim）

```
fresnel = pow(1 - saturate(dot(N, V)), RimPower)
litSide = Smoothstep(0.0, 0.3, dot(N, L))                 // 只有面向主光的半侧才有 rim
lookFade = 1 - pow(saturate(dot(Negate(V), L)), 2)        // 视线转向光源 → rim 衰减到 0
rimBase = fresnel * litSide * lookFade * RimStrength

// 横向强反光：法线越接近水平（侧面），强度越高；逐材质可调
horizontal = 1 - abs(N.y)
rimStrong = fresnel * litSide * lookFade * StrongRimStrength * horizontal

rimColor = RimColor * (rimBase + rimStrong)
```

验收动作见 G-3：绕物体转相机，背光侧轮廓亮、正对月光方向时 rim 消失。

### B-6 附加光节流（Additional Light Cutoff）

```
ndl2 = saturate(dot(N, addDir))
addBand = Smoothstep(AdditionalLightCutoff - 0.05, AdditionalLightCutoff + 0.05,
                     ndl2 * addAtten)
addTerm = addColor * addBand * AdditionalLightStrength      // 只此 1 盏，其余点光不进角色
color += BaseColor * addTerm
```

应急绿点光会作为"最强附加光"进入该项 → 断电后展品自动染上应急绿，**正好服务断电演出**，不用额外写逻辑。同时把 URP Asset 的 `Additional Lights Per Object Limit` 从 8 降到 **4**（桥接只取 1 盏，8 盏白排序）。

### B-7 合成输出

```
FinalColor = color( bands + spec + rim + addTerm )
Emission   = _EmissionColor * EmissionStrength        // 默认强度 0；灯泡材质沿用原 Lit，见 E-3
Fragment: Base Color = FinalColor, Metallic=0, Smoothness=0,
          Normal(Tangent) = 世界法线转切线（或直接用 Normal WS 口）, Emission = 上式
```

Metallic/Smoothness 给 0：光照全部已手工算完，避免 URP Lit Target 再叠一层 PBR 高光。

---

## C. 材质参数表（Graph Inspector 暴露，全部美术可调）

| 参数（Shader 属性名） | 类型 | 默认 | 范围 | 作用 | 适用 |
|---|---|---|---|---|---|
| Toon Cutoff (`_ToonCutoff`) | Float | 0.50 | 0–1 | 明暗交界阈值；**调低亮部扩大，调高阴影加重** | 全部 |
| Band Softness (`_BandSoftness`) | Float | 0.04 | 0.005–0.15 | 交界 smoothstep 半宽；越小越硬 | 全部 |
| Shadows Floor (`_ShadowsFloor`) | Float | 0.32 | 0.1–0.6 | 最暗部亮度下限（夜馆偏高防死黑） | 全部 |
| Bands 3 (`_BANDS3`) | Keyword Bool | On | 2阶/3阶 | 色阶数量切换 | 全部 |
| Extra Band Thickness (`_ExtraBandThickness`) | Float | 0.18 | 0–0.35 | 中调色带厚度（3 阶 & 模式 B 共用） | 3阶/头发/金属 |
| Spec Mode (`_SPECMODE_B`) | Keyword Enum | Brush | Brush/Patch | A 笔触 / B 噪点斑块 | 全部 |
| Specular Strength (`_SpecularStrength`) | Float | 0.35 | 0–1 | 高光总强度 | 全部 |
| Specular Power (`_SpecularPower`) | Float | 48 | 8–128 | 高光收紧程度 | 全部 |
| Spec Cutoff (`_SpecCutoff`) | Float | 0.5 | 0–1 | 高光出现阈值 | 全部 |
| Paintbrush Strokes Size (`_StrokesSize`) | Float | 0.06 | 0.01–0.3 | 笔触条带尺寸（米，物体空间） | 模式 A |
| Paintbrush Strokes Angle (`_StrokesAngle`) | Float | 35 | 0–180 | 笔触角度（度） | 模式 A |
| Specular Noise Size (`_SpecularNoiseSize`) | Float | 0.09 | 0.02–0.4 | 噪点斑块尺寸（米） | 模式 B |
| Rim Strength (`_RimStrength`) | Float | 0.35 | 0–1 | 常规边缘光 | 全部 |
| Rim Power (`_RimPower`) | Float | 4 | 1–8 | 边缘光收窄 | 全部 |
| **Strong Rim Strength (`_StrongRimStrength`)** | Float | 0.25 | 0–1.5 | **横向强反光，逐材质调**（黄铜 0.6、石膏 0.15、布料 0） | 全部 |
| Rim Color (`_RimColor`) | Color | #FFE9C4 | — | 边缘光色（夜馆暖月光） | 全部 |
| **Additional Light Cutoff (`_AdditionalLightCutoff`)** | Float | 0.55 | 0–1 | 附加光亮斑阈值，防小光源打爆 | 全部 |
| Additional Light Strength (`_AdditionalLightStrength`) | Float | 0.5 | 0–1 | 附加光贡献上限 | 全部 |
| Shadow Tint Color (`_ShadowTintColor`) | Color | #24324A | — | 阴影偏色（对齐断电冷青） | 全部 |
| Ambient Mix (`_AmbientMix`) | Float | 0.5 | 0–1 | 阴影混入探针环境色比例 | 全部 |
| Main Light Tint (`_MainLightTint`) | Color | #FFF4E0 | — | 亮部光色 | 全部 |
| Base Color (`_BaseColor`) | Color | 各材质原色 | — | **名字不可改**（MPB 兼容） | 全部 |
| Emission Color (`_EmissionColor`) | Color(HDR) | 黑 | — | **名字不可改**（MPB 兼容） | 自发光件 |

### 逐材质预设（本项目资产直接抄）

| 材质/资产 | 模式 | Cutoff | Floor | 3阶 | StrongRim | 备注 |
|---|---|---|---|---|---|---|
| 白羽鸡 / 奶蛋 / 鸡块 / 仙人掌（Exhibit_02/04/05/06） | A 笔触 | 0.50 | 0.35 | On | 0.10 | 哑光"皮肤"，StrokesSize 0.05 |
| 咸鱼王（Exhibit_01）鱼身 | B 斑块 | 0.48 | 0.32 | On | 0.45 | 鱼鳞湿反光，NoiseSize 0.06 |
| 路由器 / 碎屏手机 / 老电脑（Exhibit_03、Decor_14/15） | B 斑块 | 0.52 | 0.30 | On | 0.30 | 塑料亮壳；屏幕自发光槽不动 |
| 黄铜件（M_Brass：隔离柱/吊灯/画框衬/铭牌） | B 斑块 | 0.45 | 0.30 | On | **0.60** | 金属感主要靠 StrongRim + 斑块高光，不用真 Metallic |
| 石膏胸像 / 石材展台（M_Stone_*） | A 笔触 | 0.50 | 0.34 | On | 0.15 | 笔触大而淡：StrokesSize 0.12、SpecStrength 0.15 |
| 深木 / 酒红绒（M_Wood_Dark / M_Velvet_Red） | A 笔触 | 0.52 | 0.32 | Off(2阶) | 0.0 | 布料 2 阶足够，绒绳不要高光 |
| 墙 / 地 / 天花（MM_ToonScene 变体） | 无高光 | 0.55 | 0.38 | Off | 0.0 | 见 E-2 |

---

## D. Renderer Feature 与后处理配置

### D-1 管线开关（三档 URP Asset + ForwardRenderer）

| 项 | High | Medium | Low | 位置 |
|---|---|---|---|---|
| Depth Texture | ✅ | ✅ | ✅ | URP Asset（描边必需） |
| Opaque Texture | ✅ | ✅ | ❌ | URP Asset（Kuwahara 需要 Color 输入；Low 关油画） |
| Depth Normals | 由 Feature `ConfigureInput(Normal)` 自动触发 DepthNormals Prepass | 同 | Low 描边退化为纯深度，不请求 Normal | Feature 代码控制 |
| MSAA | **改 Off**（现为 2x） | Off | Off | MSAA 与深度法线边缘检测叠加易出脏线；抗锯齿交给相机 SMAA |
| HDR | On | On | Off | 现 High 已 On |
| Color Grading Mode | **改 HDR**（现为 LDR） | HDR | LDR | Bloom 质量需要 |
| Additional Lights Per Object | **8 → 4** | 4 | 2（Vertex 亦可） | 桥接只取 1 盏 |
| 主光阴影 | 2048 / 2 级联 / 50m（维持） | 1024 / 2 / 35m | 1024 / 1 / 25m | 夜馆室内视距短，50m 足够 |
| Render Scale | 1.0 | 1.0 | 0.85（移动端兜底） | — |

### D-2/D-3/D-4 一个 Feature 串三个 Pass：MM_PainterlyFeature

**顺序：Kuwahara（油画）→ Posterize+ShadowTint（二分色块/阴影偏色）→ Outline（描边最后画，保持线条锐利）**，事件 `BeforeRenderingPostProcessing`，让 Bloom/Tonemap/AA 在其后统一收尾。挂到 `ForwardRenderer.asset`（当前为空，直接 Add）。

C# 存 `Assets/Rendering/Toon/Features/MM_PainterlyFeature.cs`（URP 14 RTHandle + Blitter 写法）：

```csharp
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class MM_PainterlyFeature : ScriptableRendererFeature
{
    [System.Serializable] public class Settings
    {
        public Material material;                       // MM_Painterly.mat（见下方 shader）
        public bool kuwahara = true;
        public bool posterize = true;
        public bool outline = true;
        public RenderPassEvent evt = RenderPassEvent.BeforeRenderingPostProcessing;
    }
    public Settings settings = new Settings();
    PainterlyPass _pass;

    public override void Create() => _pass = new PainterlyPass(settings) { renderPassEvent = settings.evt };

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
    {
        if (settings.material == null || data.cameraData.cameraType != CameraType.Game &&
            data.cameraData.cameraType != CameraType.SceneView) return;
        var input = ScriptableRenderPassInput.Color;
        if (settings.outline) input |= ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal;
        _pass.ConfigureInput(input);
        _pass.settings = settings;
        renderer.EnqueuePass(_pass);
    }

    class PainterlyPass : ScriptableRenderPass
    {
        public Settings settings;
        RTHandle _a, _b;
        public PainterlyPass(Settings s) { settings = s; }

        public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData data)
        {
            var desc = data.cameraData.cameraTargetDescriptor;
            desc.depthBufferBits = 0; desc.msaaSamples = 1;
            _a = RTHandles.Alloc(desc, name: "_PainterlyA");
            _b = RTHandles.Alloc(desc, name: "_PainterlyB");
        }

        public override void Execute(ScriptableRenderContext context, ref RenderingData data)
        {
            var cmd = CommandBufferPool.Get("MM_Painterly");
            var src = data.cameraData.renderer.cameraColorTargetHandle;
            RTHandle cur = src;
            if (settings.kuwahara)  { Blitter.BlitCameraTexture(cmd, cur, _a, settings.material, 0); cur = _a; }
            if (settings.posterize) { Blitter.BlitCameraTexture(cmd, cur, _b, settings.material, 1); cur = _b; }
            if (settings.outline)   { Blitter.BlitCameraTexture(cmd, cur, _a == cur ? _b : _a, settings.material, 2);
                                      cur = (_a == cur ? _b : _a); }
            if (cur != src) Blitter.BlitCameraTexture(cmd, cur, src);
            context.ExecuteCommandBuffer(cmd);
            CommandBufferPool.Release(cmd);
        }

        public override void OnCameraCleanup(CommandBuffer cmd)
        {
            _a?.Release(); _b?.Release(); _a = null; _b = null;
        }
    }
}
```

> 落地注意：`OnCameraSetup` 里每帧 `RTHandles.Alloc` 是 2022.3 可用写法，若 Profiler 显示分配开销，改为缓存 descriptor、仅尺寸变化时重分配。三个开关做进 Feature 面板，Low 档只留 outline（depth-only 变体见 F）。

全屏 Shader 存 `Assets/Rendering/Toon/Shaders/MM_Painterly.shader`，三个 Pass 共用 Blit 顶点（`Blit.hlsl` 的 `Vert`），核心片段如下（完整文件按此骨架补 Pass 声明）：

```hlsl
// 公共
#include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
TEXTURE2D_X(_CameraDepthTexture);   SAMPLER(sampler_CameraDepthTexture);
TEXTURE2D_X(_CameraNormalsTexture); SAMPLER(sampler_CameraNormalsTexture);
float _LineThickness;   // 1.5~2.5 px
float _DepthFalloff;    // 30~80 m
float _DepthThreshold;  // 相对深度差阈值 0.02 起
float _NormalThreshold; // 0.4 起
float4 _LineColor;      // #2A2320，夜馆不用纯黑
float _KuwaharaRadius;  // 2（5x5）
float _PosterizeLevels; // 6~10
float _PosterizeAmount; // 0.25
float4 _ShadowTint;     // #24324A
float _ShadowTintAmount;// 0.2

// Pass 0：Kuwahara（4 象限 5x5，取方差最小象限均值 → 油画笔触）
half4 FragKuwahara(Varyings i) : SV_Target
{
    float2 uv = i.texcoord; float2 t = _BlitTexture_TexelSize.xy * _KuwaharaRadius;
    float3 m[4] = {0,0,0,0}; float3 s[4] = {0,0,0,0};
    const float2 dirs[4] = {float2(-1,-1), float2(1,-1), float2(-1,1), float2(1,1)};
    [unroll] for (int q = 0; q < 4; q++)
    {
        [unroll] for (int x = 0; x <= 2; x++)
        [unroll] for (int y = 0; y <= 2; y++)
        {
            float3 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp,
                        uv + float2(x, y) * dirs[q] * t).rgb;
            m[q] += c; s[q] += c * c;
        }
        m[q] /= 9.0; s[q] = s[q] / 9.0 - m[q] * m[q];
    }
    float best = 1e9; float3 col = m[0];
    [unroll] for (int k = 0; k < 4; k++)
    {
        float var = dot(s[k], float3(0.299, 0.587, 0.114));
        if (var < best) { best = var; col = m[k]; }
    }
    return half4(col, 1);
}

// Pass 1：二分色块 + 阴影偏色（只动亮度分层与暗部色相，幅度小）
half4 FragPosterize(Varyings i) : SV_Target
{
    float3 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, i.texcoord).rgb;
    float lum = dot(c, float3(0.299, 0.587, 0.114));
    float steps = max(_PosterizeLevels, 2.0);
    // 软量化：在量化值附近保留 20% 连续过渡，避免全局硬色阶
    float q = floor(lum * steps) / steps;
    float soft = lerp(lum, q + 0.5 / steps, 0.8);
    float3 poster = c * (soft / max(lum, 1e-4));
    c = lerp(c, poster, _PosterizeAmount);
    float dark = 1.0 - smoothstep(0.05, 0.35, lum);
    c = lerp(c, c * _ShadowTint.rgb * 2.0, dark * _ShadowTintAmount);
    return half4(c, 1);
}

// Pass 2：Depth + Normal Roberts Cross 描边，远景淡化
half4 FragOutline(Varyings i) : SV_Target
{
    float2 uv = i.texcoord;
    float2 t = _BlitTexture_TexelSize.xy * _LineThickness;
    float2 uvA = uv + float2(-t.x, -t.y), uvB = uv + float2(t.x, t.y);
    float2 uvC = uv + float2(t.x, -t.y), uvD = uv + float2(-t.x, t.y);
    float dA = SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_CameraDepthTexture, uvA).r;
    float dB = SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_CameraDepthTexture, uvB).r;
    float dC = SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_CameraDepthTexture, uvC).r;
    float dD = SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_CameraDepthTexture, uvD).r;
    float eA = LinearEyeDepth(dA, _ZBufferParams), eB = LinearEyeDepth(dB, _ZBufferParams);
    float eC = LinearEyeDepth(dC, _ZBufferParams), eD = LinearEyeDepth(dD, _ZBufferParams);
    float e0 = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_CameraDepthTexture, uv).r, _ZBufferParams);
    // 相对深度差：除以自身深度，远处不因绝对差大而误判
    float depthEdge = (abs(eA - eB) + abs(eC - eD)) / max(e0, 1e-3);
    depthEdge = smoothstep(_DepthThreshold, _DepthThreshold * 2.0, depthEdge);
    float3 nA = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_CameraNormalsTexture, uvA).rgb;
    float3 nB = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_CameraNormalsTexture, uvB).rgb;
    float3 nC = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_CameraNormalsTexture, uvC).rgb;
    float3 nD = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_CameraNormalsTexture, uvD).rgb;
    float3 dn1 = nB - nA, dn2 = nD - nC;
    float normalEdge = sqrt(dot(dn1, dn1) + dot(dn2, dn2));
    normalEdge = smoothstep(_NormalThreshold, _NormalThreshold * 1.5, normalEdge);
    float edge = saturate(max(depthEdge, normalEdge * 0.8));
    // 远景平滑淡化：_DepthFalloff 米外线条归零
    float fade = 1.0 - smoothstep(_DepthFalloff * 0.5, _DepthFalloff, e0);
    float3 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
    return half4(lerp(scene, _LineColor.rgb, edge * fade * _LineColor.a), 1);
}
```

Depth+Normal 边缘检测的采样与阈值组织方式参考通用 URP 后处理描边实现（Roberts/Sobel 差分 + 法线差平方和），Feature/Pass 挂接结构参考 Cyanilux 的 URP 14 Custom Renderer Feature 教程。

### D-5 Feature 面板默认值

| 参数 | 默认 | 建议范围 | 说明 |
|---|---|---|---|
| Line Thickness | **1.8 px** | 1.5–2.5 | 1080p 基准；分辨率变化按 `Screen.height/1080` 缩放（执行 Agent 在 Feature 里乘系数） |
| Depth Falloff | **45 m** | 30–80 | 中庭最长视距 ~30m，45m 保证厅内全程有线、门外远景无线 |
| Depth Threshold | 0.02 | 0.01–0.05 | 相对深度差 |
| Normal Threshold | 0.4 | 0.2–0.8 | 低模硬边法线差大，0.4 只描轮廓和硬转折 |
| Line Color | #2A2320, A=0.85 | — | 深暖褐，夜里不抢应急绿 |
| Kuwahara Radius | 2 | 1–3 | 2=5x5；3=7x7 仅 PC 截图模式 |
| Posterize Levels / Amount | 8 / 0.25 | 6–10 / 0–0.4 | Amount 是油画感与"脏"的平衡阀 |
| Shadow Tint / Amount | #24324A / 0.2 | 0–0.35 | 与角色阴影偏色同色，全局统一 |

### D-6 Volume（把 MuseumNightVolumeProfile 空壳填上）

| 组件 | 参数 | 值 |
|---|---|---|
| Tonemapping | Mode | **Neutral**（保色相，ACES 会把应急绿偏黄） |
| Bloom | Threshold / Intensity / Scatter | 1.1 / 0.6 / 0.65（只让灯泡、应急绿、天窗溢出） |
| Color Adjustments | Post Exposure / Saturation | 0.1 / +8 |
| White Balance | Temperature | -8（夜馆偏冷） |
| Vignette | Intensity / Smoothness | 0.22 / 0.5（逃生压迫感，别太重） |
| Film Grain | Intensity | 0.08（配合 Kuwahara 的"画布颗粒"） |
| Shadows Midtones Highlights | Shadows | 微偏青蓝（与 #24324A 同向） |
| 相机 Antialiasing | SMAA（High/Medium）/ FXAA（Low） | 替代关掉的 MSAA |

断电时由 `NightLightingController` 顺手把 Volume 的 White Balance 再 -10、Bloom Intensity +0.2（应急绿更醒目）——给执行 Agent 的可选增强，非必需。

---

## E. 角色 / 场景 / 自发光分别的材质规范（原"植被"槽位按项目实际替换）

### E-1 展品与道具（"角色"层）→ MM_ToonCharacter

- 6 核心展品 + 20 装饰 + 9 道具的**纯色槽**全部换 MM_ToonCharacter，`_BaseColor` 直接抄现有材质色值（清单第 5 节 / 道具交付说明第 3 节的 Hex）。
- 预设按 C 节表；黄铜不再用 Metallic=0.55 的 PBR 金属，改"B 模式 + StrongRim 0.6"模拟。
- 保留原 BoxCollider、根名、MPB 流程不动。

### E-2 墙面 / 地面 / 天花（"场景"层）→ MM_ToonScene（同图删模块的变体）

- 复制 MM_ToonCharacter 删掉 Specular、Rim、附加光三模块（或做成 SubGraph 开关），只留 **2 阶色带 + Floor 0.38 + 探针环境色**。
- 大面积墙用高 Floor：夜馆墙面是"背景画布"，不能被色带切出大花脸。
- Cutoff 0.55：让月光只在地面/墙面留下柔和的大块明暗，配合后处理 Kuwahara 出油画底。
- 地面想要 BotW 式"光池"，靠射灯柱的附加光节流参数（Cutoff 0.55）自然形成亮斑，不用贴花。

### E-3 自发光件（灯泡 / 应急灯 / 天窗 / 屏幕）→ **不换 Shader**

- `M_Lamp_Warm`、应急绿、`M_Glass_Moon`、屏幕类自发光槽**维持现有 URP Lit/Unlit**：它们是 Bloom 源和 MPB 断电控制对象，换 NPR 没有收益只有回归风险。
- 天窗玻璃保持透明 + 自发光，排除在描边外（透明物体不写深度，天然不进边缘检测，符合预期）。

### E-4 技术边界（明确不做）

- 本方案为**纯动态着色**：不做 Lightmap 烘焙；静态间接光靠 **Light Probes（Baked GI 节点已接入）+ 后处理阴影偏色**弥补。现有场景本来就"未烘焙"，一致。
- 体积光 / 大气散射 / 上帝光属于场景渲染范畴，**不塞进角色 Shader**；夜馆想要天窗光柱，后续用半透明面片 + 软粒子单独做，不进本期。
- 不做背面外扩描边（低模硬边会裂），全项目统一屏幕空间描边。

---

## F. 性能预算与降级方案

### 预算（1080p，PC 参考卡 GTX 1650 / 核显 Iris Xe 两级）

| 项 | 预算 | 说明 |
|---|---|---|
| MM_ToonCharacter 单材质 | ≈ URP Simple Lit 同档（ALU ~90，采样 0 贴图 + 1 阴影） | 程序化噪声/条带是 ALU，无贴图带宽 |
| DepthNormals Prepass | ≤ 0.5 ms | 全场 <150 个 renderer、总面数 <2 万三角，压力极小 |
| Kuwahara 5x5（36 taps 全屏） | ≤ 1.2 ms（1650）/ ≤ 2.5 ms（核显） | 核显超预算 → Radius 1（3x3, 16 taps）或半分辨率+双线性合成 |
| Posterize+Tint | ≤ 0.1 ms | 3 taps |
| Outline | ≤ 0.4 ms | 9 taps |
| 后处理合计 | **≤ 2 ms（1650）/ ≤ 3.5 ms（核显）** | 60fps 帧预算 16.6ms 的 ~12–20% |
| 角色总面数 | 维持现状（6 核心 3638 + 20 装饰 7164 + 道具 2416 ≈ 1.3 万） | NPR 不新增面数 |

### 三档降级（对应现有三张 URP Asset）

| 开关 | High（PC） | Medium（核显/轻薄本） | Low（移动端/兜底） |
|---|---|---|---|
| 色阶 | 3 阶 | 3 阶 | **2 阶**（_BANDS3 off） |
| 高光 | A/B 全开 | 开，SpecStrength×0.7 | **关**（Keyword 剥离） |
| Rim | 全开 | 全开 | 只留 rimBase，关 StrongRim |
| Kuwahara | Radius 2 | Radius 1 | **关** |
| Posterize | 0.25 | 0.2 | 关 |
| 描边 | Depth+Normal，1.8px | Depth+Normal，1.5px | **Depth-only**（不请求 Normal，省 Prepass），1.5px |
| 阴影 | 2048/2/50m | 1024/2/35m | 1024/1/25m |
| AA | SMAA | SMAA | FXAA |
| Render Scale | 1.0 | 1.0 | 0.85 |
| HDR/Grading | On/HDR | On/HDR | Off/LDR |

移动端补充：附加光 Per Object = 2；Bloom Scatter 降到 0.5；Film Grain 关；应急绿保留（玩法可读性优先于性能项）。

---

## G. 验收标准（逐条可操作，截图留档进报审材料）

**G-1 基础角色材质**
- 白羽鸡在射灯下：肉眼数出 **3 条色带**（亮/中/暗），交界是柔边不是锯齿硬切；把 BandSoftness 从 0.04 → 0.15，交界带宽可见变宽。
- ToonCutoff 0.5 → 0.3：亮部面积明显扩大；→ 0.7：阴影加重。两个方向各截一张。
- 切 2 阶 Keyword：中调带消失，帧率不降反升（变体剥离生效）。
- 咸鱼王用 B 模式：高光呈**离散斑块**且随 SpecularNoiseSize 变大而变粗；白羽鸡 A 模式高光呈**斜向笔触条**，改 StrokesAngle 条带方向跟着转。

**G-2 描边**
- 1080p 截图放大：轮廓线宽 **1.5–2.5px**，颜色 #2A2320 非纯黑。
- 相机从展品 2m 退到 30m：线条**平滑变淡直至消失**，无闪烁脏线；DepthFalloff 设 30 与 80 各录一段对比。
- 透明天窗、自发光灯泡上不出现描边。
- 关闭 MSAA 后开启 SMAA：斜轮廓无阶梯。

**G-3 边缘光**
- 固定展品，绕转相机：背光观察时轮廓有暖色亮边；**转到正对月光方向时 rim 减弱→消失**（lookFade 生效）。
- 把黄铜 StrongRimStrength 0 → 0.6：柱身**侧面水平方向**反光明显增强，顶面几乎不变（horizontal 掩码生效）。
- 布料（绒绳）StrongRim=0：无金属感串味。

**G-4 Shadows Floor**
- 把展品放进纯阴影区（展台背面），取色器测最暗像素：**亮度 ≥ BaseColor × Floor**（Floor 0.32 时 RGB 不低于原色 32%），且色相偏 #24324A 冷青而非灰黑。
- 主光旋转 180°：暗部不出现死黑块；探针环境色变化时暗部色调跟着变（AmbientMix 生效）。

**G-5 后处理整体氛围**
- 开/关 Kuwahara 对比：墙面地面出现**油画笔触色块**，但展品轮廓仍可辨认（Radius 2 不过糊）；UI 与文字不受影响（Feature 在 UI 之前）。
- 二分色块 Amount 0.25：地面明暗呈软分层，无大面积 banding 脏带。
- **断电回归（本项目特有，一票否决项）**：拉总闸 → 1 秒过渡内暖灯灭、灯泡 MPB 自发光熄灭、应急绿亮起；展品作为"最强附加光"接受者自动染绿；恢复供电后所有材质完整还原（MPB 清空无残留）。
- Frame Debugger 顺序：DepthNormals Prepass → Opaques → MM_Painterly(Kuwahara→Posterize→Outline) → Bloom/Tonemap/SMAA → UI。

**G-6 性能**
- Profiler GPU 计时达 F 节预算；三档切换无报错、无粉红材质；Low 档关 Normal 后 Prepass 消失。

---

## H. 分阶段交付顺序

| 阶段 | 内容 | 产物 | 预估 |
|---|---|---|---|
| **P1 基础角色方案** | ToonLightBridge.hlsl + MM_ToonCharacter（色带/Floor/A-B 高光/Rim/附加光节流）+ 6 展品材质预设 + MM_PainterlyFeature 只开 Outline pass | `Assets/Rendering/Toon/`（Shaders/SubGraphs/Features/Materials）；G-1~G-4 截图 | 0.5–1 天 |
| **P2 后处理叠加** | 开 Kuwahara + Posterize/ShadowTint pass；填 MuseumNightVolumeProfile（Tonemap/Bloom/白平衡/颗粒/SMAA）；关 MSAA、改 HDR Grading、附加光 8→4 | G-5 氛围对比图 + 断电回归记录 | 0.5 天 |
| **P3 场景适配与收尾** | MM_ToonScene 变体铺墙/地/天花；道具套件 9 件与 20 装饰件批量换材质（Editor 脚本按材质名映射）；三档 URP Asset 按 F 节配置；G-6 性能实测 | 三档画质截图 + Profiler 数据 + 报审素材来源页补一行"NPR 着色为自制 Shader Graph + 开源思路参考（BotW-ToonShader / CelLookPostProcess），未引入外部贴图模型" | 0.5 天 |

**执行注意**：
1. 先在一个测试场景（复制 Whitebox）里做 P1，验收通过再动主场景；主场景改动前备份 `Whitebox.unity`。
2. 换材质用 Editor 批处理脚本（项目已有 `PropKitSetup.cs`/`MuseumAssetSetup.cs` 同类先例），按"原材质名 → Toon 材质 + _BaseColor 抄色值"映射，**自发光槽跳过**。
3. 所有新增文件收敛在 `Assets/Rendering/Toon/`，回滚 = 删目录 + 还原材质引用（批处理脚本同时生成还原映射表）。
4. 本方案不含 Lightmap 烘焙、体积光、背面外扩描边、外部贴图——与项目"纯色无贴图、未烘焙"的报审口径一致。