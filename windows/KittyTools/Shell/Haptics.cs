// 触控板触感「跨过门槛的那一下」（PLAN-v63 §8，mac Shell/Haptics.swift）：截图框选吸到边上、角落缩略图拉过甩走的门槛、
// 刘海岛切歌 / 展开 / 推过一半 / 进度拖到头。设置 › 通用 › 高级「触控板触感」（Haptics，默认开）开着才打。
//
// 用的是 Windows 11 24H2 起的 Windows.Devices.Haptics.InputHapticsManager：震的是最近把输入送到这个线程的那个设备（带触感的
// 触控板、鼠标、笔），设备没有触感就什么都没有。工程的 SDK 是 22621，没有它的投影：按 vtable 调（接口编号和方法先后照
// Windows SDK 的 windows.devices.haptics.h），省得为它升 SDK。旧系统上第一次就认出来，以后不再试。
// ponytail: 以后升到带它的 SDK（10.0.28000）可以换成投影，这个文件剩十来行。

using System.Runtime.InteropServices;
using KittyTools.Infrastructure;

namespace KittyTools;

/// <summary>波形（KnownSimpleHapticsControllerWaveforms，HID 触感规范的编号）。</summary>
internal enum HapticWave : ushort
{
    /// <summary>到头了（mac .levelChange）。</summary>
    Collide = 0x1012,

    /// <summary>对上了、过了门槛（mac .alignment）。</summary>
    Align = 0x1013,

    /// <summary>换了一个（mac .generic）。</summary>
    Step = 0x1014,
}

internal static class Haptics
{
    /// <summary>UI 线程的那个对象（系统对同一个线程总给同一个），一直留着；只在 UI 线程上用。</summary>
    private static IntPtr _manager;

    private static bool _unavailable;

    /// <summary>轻轻一下。只在 UI 线程上调；开关关着、系统或设备不支持时什么都不做，不抛。</summary>
    public static unsafe void Tap(HapticWave wave = HapticWave.Align)
    {
        if (_unavailable || !SettingsService.Current.Haptics)
        {
            return;
        }

        if (_manager == IntPtr.Zero && !Open())
        {
            _unavailable = true;
            Log.Info("haptics.unavailable");
            return;
        }

        // IInputHapticsManager：TrySendHapticWaveform(波形, 退路, out 打没打)。退路 0 = 系统按设备挑；没打成（设备没有触感）不算错
        byte played;
        var table = *(void***)_manager;
        _ = ((delegate* unmanaged[Stdcall]<IntPtr, ushort, ushort, byte*, int>)table[9])(_manager, (ushort)wave, 0, &played);
    }

    private static unsafe bool Open()
    {
        if (WinRtFactory.TryGet("Windows.Devices.Haptics.InputHapticsManager", new Guid("7bb40f77-e187-5322-844e-aa58223c281a"), out var factory) < 0)
        {
            return false;
        }

        // IInputHapticsManagerStatics：6 IsSupported、7 IsHapticDevicePresent、8 GetForCurrentThread
        var table = *(void***)factory;
        byte supported = 0;
        var manager = IntPtr.Zero;
        var opened = ((delegate* unmanaged[Stdcall]<IntPtr, byte*, int>)table[6])(factory, &supported) >= 0 && supported != 0 &&
                     ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)table[8])(factory, &manager) >= 0 && manager != IntPtr.Zero;
        Marshal.Release(factory);
        _manager = manager;
        return opened;
    }
}
