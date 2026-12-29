// 录屏在开着 HDR 的屏上不过曝（2026-12-08）：WGC 的浮点帧（scRGB，线性，1.0 = 80 尼特）→ 8 位 sRGB，给 HdrFrameConverter 用。
// 数学和 Core HdrToneMap.ConvertRow 一样：除以 SDR 白；负值和 NaN 当 0，无穷大先收到 Half 的最大有限值；最亮的通道超过 1 时
// 三个通道等比压到 1；最后查 HdrToneMap 那张编码表（线性 [0, 1] 等分 Steps 格 → sRGB 8 位）。
// 改了以后跑 windows/tools/hdr-shader.ps1 重新生成 HdrToSdrShaders.cs（要 Windows SDK 的 fxc.exe；/Gis 按 IEEE 算，不许编译器改写 NaN 的比较）。

Texture2D<float4> Source : register(t0);

// HdrToneMap 的编码表：Steps + 1 个字节（R8_UINT 缓冲）。
Buffer<uint> Table : register(t1);

cbuffer Params : register(b0)
{
    float Inverse; // 1 / SDR 白
    float Steps;   // 编码表的格数（HdrToneMap.EncodeSteps）
    int2 Offset;   // 源像素 = 目标像素 + Offset
};

// 整屏一个三角形：0 → 左上、1 → 右边出界、2 → 下边出界（顺时针，默认的背面剔除留着它）。
float4 VS(uint id : SV_VertexID) : SV_Position
{
    float2 corner = float2((id << 1) & 2, id & 2);
    return float4(corner * float2(2, -2) + float2(-1, 1), 0, 1);
}

float Scale(float value)
{
    return value > 0 ? min(value, 65504) * Inverse : 0;
}

// 和 HdrToneMap.Encode 一样：不大于 0 → 0，不小于 1 → 255，中间查表；输出 k / 255，写进 UNORM 目标就是 k。
float Encode(float value)
{
    if (!(value > 0))
    {
        return 0;
    }

    if (value >= 1)
    {
        return 1;
    }

    return Table[(uint)(value * Steps + 0.5)] / 255.0;
}

float4 PS(float4 position : SV_Position) : SV_Target
{
    float3 color = Source.Load(int3(int2(position.xy) + Offset, 0)).rgb;
    float r = Scale(color.r);
    float g = Scale(color.g);
    float b = Scale(color.b);
    float peak = max(r, max(g, b));
    if (peak > 1)
    {
        float down = 1 / peak;
        r *= down;
        g *= down;
        b *= down;
    }

    return float4(Encode(r), Encode(g), Encode(b), 1);
}
