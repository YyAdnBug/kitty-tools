// 录屏在开着 HDR 的屏上不过曝（2026-12-08，截图那一半见 Screenshot/HdrCapture.cs）：WgcRecorder 在 HDR 屏上让帧池给
// R16G16B16A16Float（scRGB），这里每帧在 GPU 上用一个像素着色器换算成 B8G8R8A8 再交给编码器——CPU 换算（HdrToneMap.ConvertRow）
// 2560 × 1440 一帧约 17 ms，30 / 60 fps 跟不上。数学和 ConvertRow 一样（HdrToSdr.hlsl），sRGB 编码查的就是 HdrToneMap 那张表
// （传成一个 R8_UINT 缓冲），所以两边出的 8 位值一样（--capture-probe=hdr-record 逐像素比）。
// 着色器字节码是 fxc 预先编好、嵌进来的（HdrToSdrShaders.cs，windows/tools/hdr-shader.ps1 生成）：不在运行时加载 d3dcompiler_47.dll 现编。
// 和录屏共用一个 D3D 设备、在编码线程上画：每次画都锁住设备、先清掉管线状态再设全（Win2D 的点按圈、缩放器也在这个设备上画），画完再清掉。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32.Graphics.Direct3D;
using Windows.Win32.Graphics.Direct3D10;
using Windows.Win32.Graphics.Direct3D11;
using Windows.Win32.Graphics.Dxgi.Common;

namespace KittyTools;

internal sealed unsafe class HdrFrameConverter : IDisposable
{
    private readonly D3DContext _context;
    private readonly Dictionary<IntPtr, IntPtr> _targets = new();
    private ID3D11VertexShader* _vertex;
    private ID3D11PixelShader* _pixel;
    private ID3D11Buffer* _table;
    private ID3D11ShaderResourceView* _tableView;
    private ID3D11Buffer* _constants;
    private ID3D10Multithread* _lock;

    /// <summary>ToSdr 的那张 8 位纹理（缩放那两条路用；第一次用到才建）。</summary>
    private ID3D11Texture2D* _frame;
    private bool _warned;

    private HdrFrameConverter(D3DContext context, float whiteScale)
    {
        _context = context;
        WhiteScale = whiteScale;
    }

    /// <summary>这块屏的 SDR 白（HdrCapture.WhiteScaleOf；录制中会变：挪了屏、拖了「SDR 内容亮度」）。</summary>
    public float WhiteScale { get; set; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Params
    {
        public float Inverse;
        public float Steps;
        public int OffsetX;
        public int OffsetY;
    }

    public static HdrFrameConverter? TryCreate(D3DContext context, float whiteScale)
    {
        var converter = new HdrFrameConverter(context, whiteScale);
        try
        {
            converter.Build();
            return converter;
        }
        catch (Exception ex)
        {
            Log.Warn($"wgc.hdr-converter-failed {ex.GetType().Name} 0x{ex.HResult:X8}");
            converter.Dispose();
            return null;
        }
    }

    private void Build()
    {
        var device = _context.Device;
        fixed (byte* vertex = HdrToSdrShaders.Vertex)
        fixed (byte* pixel = HdrToSdrShaders.Pixel)
        {
            ID3D11VertexShader* vertexShader;
            device->CreateVertexShader(vertex, (nuint)HdrToSdrShaders.Vertex.Length, null, &vertexShader);
            _vertex = vertexShader;
            ID3D11PixelShader* pixelShader;
            device->CreatePixelShader(pixel, (nuint)HdrToSdrShaders.Pixel.Length, null, &pixelShader);
            _pixel = pixelShader;
        }

        // 编码表：EncodeSteps + 1 个字节，补到 16 的倍数（多出来的着色器读不到）
        var count = HdrToneMap.EncodeTable.Length;
        var padded = new byte[(count + 15) / 16 * 16];
        HdrToneMap.EncodeTable.CopyTo(padded);
        fixed (byte* bytes = padded)
        {
            var tableDesc = new D3D11_BUFFER_DESC
            {
                ByteWidth = (uint)padded.Length,
                Usage = D3D11_USAGE.D3D11_USAGE_IMMUTABLE,
                BindFlags = D3D11_BIND_FLAG.D3D11_BIND_SHADER_RESOURCE,
            };
            var data = new D3D11_SUBRESOURCE_DATA { pSysMem = bytes };
            ID3D11Buffer* table;
            device->CreateBuffer(&tableDesc, &data, &table);
            _table = table;
        }

        var viewDesc = new D3D11_SHADER_RESOURCE_VIEW_DESC
        {
            Format = DXGI_FORMAT.DXGI_FORMAT_R8_UINT,
            ViewDimension = D3D_SRV_DIMENSION.D3D_SRV_DIMENSION_BUFFER,
        };
        viewDesc.Anonymous.Buffer.Anonymous1.FirstElement = 0;
        viewDesc.Anonymous.Buffer.Anonymous2.NumElements = (uint)count;
        ID3D11ShaderResourceView* tableView;
        device->CreateShaderResourceView((ID3D11Resource*)_table, &viewDesc, &tableView);
        _tableView = tableView;

        var constantDesc = new D3D11_BUFFER_DESC
        {
            ByteWidth = (uint)sizeof(Params),
            Usage = D3D11_USAGE.D3D11_USAGE_DEFAULT,
            BindFlags = D3D11_BIND_FLAG.D3D11_BIND_CONSTANT_BUFFER,
        };
        ID3D11Buffer* constants;
        device->CreateBuffer(&constantDesc, null, &constants);
        _constants = constants;

        var iid = typeof(ID3D10Multithread).GUID;
        ID3D10Multithread* multithread = null;
        if (device->QueryInterface(&iid, (void**)&multithread).Succeeded)
        {
            _lock = multithread;
        }
    }

    /// <summary>
    /// 把浮点帧 <paramref name="source"/> 里 (sourceLeft, sourceTop, width, height) 那一块换算后画进 8 位的 <paramref name="target"/>
    /// 的 (targetLeft, targetTop)，一个像素对一个像素（代替 CopySubresourceRegion）。target 要能当渲染目标。
    /// </summary>
    public bool Draw(
        ID3D11Texture2D* source, int sourceLeft, int sourceTop, int width, int height,
        ID3D11Texture2D* target, int targetLeft, int targetTop)
    {
        if (width <= 0 || height <= 0)
        {
            return false;
        }

        ID3D11ShaderResourceView* view = null;
        if (_lock is not null)
        {
            _lock->Enter();
        }

        try
        {
            var renderTarget = TargetView(target);
            _context.Device->CreateShaderResourceView((ID3D11Resource*)source, null, &view);
            var parameters = new Params
            {
                Inverse = 1f / (WhiteScale > 0 ? WhiteScale : 1f),
                Steps = HdrToneMap.EncodeSteps,
                OffsetX = sourceLeft - targetLeft,
                OffsetY = sourceTop - targetTop,
            };
            var context = _context.Context;
            context->ClearState();
            context->UpdateSubresource((ID3D11Resource*)_constants, 0, null, &parameters, 0, 0);
            context->IASetPrimitiveTopology(D3D_PRIMITIVE_TOPOLOGY.D3D_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
            context->VSSetShader(_vertex, null, 0);
            context->PSSetShader(_pixel, null, 0);
            var views = stackalloc ID3D11ShaderResourceView*[2] { view, _tableView };
            context->PSSetShaderResources(0, 2, views);
            var constants = _constants;
            context->PSSetConstantBuffers(0, 1, &constants);
            var viewport = new D3D11_VIEWPORT
            {
                TopLeftX = targetLeft,
                TopLeftY = targetTop,
                Width = width,
                Height = height,
                MinDepth = 0,
                MaxDepth = 1,
            };
            context->RSSetViewports(1, &viewport);
            context->OMSetRenderTargets(1, &renderTarget, null);
            context->Draw(3, 0);
            context->ClearState();
            return true;
        }
        catch (Exception ex)
        {
            if (!_warned)
            {
                _warned = true;
                Log.Warn($"wgc.hdr-convert-failed {ex.GetType().Name} 0x{ex.HResult:X8}");
            }

            return false;
        }
        finally
        {
            if (view is not null)
            {
                view->Release();
            }

            if (_lock is not null)
            {
                _lock->Leave();
            }
        }
    }

    /// <summary>
    /// 整张浮点帧换算进自己的一张一样大的 8 位纹理（尺寸变了就重建）：缩放那两条路（WgcScaler）拿它当源。出错返回 null。
    /// 返回的纹理归这里管，下一次调用会覆盖它。
    /// </summary>
    public ID3D11Texture2D* ToSdr(ID3D11Texture2D* source)
    {
        D3D11_TEXTURE2D_DESC sourceDesc;
        source->GetDesc(&sourceDesc);
        if (_frame is not null)
        {
            D3D11_TEXTURE2D_DESC frameDesc;
            _frame->GetDesc(&frameDesc);
            if (frameDesc.Width != sourceDesc.Width || frameDesc.Height != sourceDesc.Height)
            {
                Forget(_frame);
                _frame->Release();
                _frame = null;
            }
        }

        if (_frame is null)
        {
            _frame = _context.CreateTexture((int)sourceDesc.Width, (int)sourceDesc.Height, renderTarget: true);
            if (_frame is null)
            {
                return null;
            }
        }

        return Draw(source, 0, 0, (int)sourceDesc.Width, (int)sourceDesc.Height, _frame, 0, 0) ? _frame : null;
    }

    private ID3D11RenderTargetView* TargetView(ID3D11Texture2D* target)
    {
        if (_targets.TryGetValue((IntPtr)target, out var cached))
        {
            return (ID3D11RenderTargetView*)cached;
        }

        ID3D11RenderTargetView* created;
        _context.Device->CreateRenderTargetView((ID3D11Resource*)target, null, &created);
        _targets[(IntPtr)target] = (IntPtr)created;
        return created;
    }

    private void Forget(ID3D11Texture2D* target)
    {
        if (_targets.Remove((IntPtr)target, out var view))
        {
            ((ID3D11RenderTargetView*)view)->Release();
        }
    }

    public void Dispose()
    {
        foreach (var view in _targets.Values)
        {
            ((ID3D11RenderTargetView*)view)->Release();
        }

        _targets.Clear();
        if (_frame is not null)
        {
            _frame->Release();
            _frame = null;
        }

        if (_tableView is not null)
        {
            _tableView->Release();
            _tableView = null;
        }

        if (_table is not null)
        {
            _table->Release();
            _table = null;
        }

        if (_constants is not null)
        {
            _constants->Release();
            _constants = null;
        }

        if (_pixel is not null)
        {
            _pixel->Release();
            _pixel = null;
        }

        if (_vertex is not null)
        {
            _vertex->Release();
            _vertex = null;
        }

        if (_lock is not null)
        {
            _lock->Release();
            _lock = null;
        }
    }
}
