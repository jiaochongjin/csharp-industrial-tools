using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetPortDebug.Core.Models;
using NetPortDebug.Services;

namespace NetPortDebug.ViewModels;

/// <summary>帧抓包页：汇总所有协议调试页收发的数据帧。</summary>
public sealed partial class FrameMonitorViewModel : ObservableObject
{
    private readonly IFrameLogService _frames;

    public FrameMonitorViewModel(IFrameLogService frames)
    {
        _frames = frames;
        _frames.Frames.CollectionChanged += OnFramesChanged;
        UpdateCount();
    }

    public ObservableCollection<FrameRecord> Frames => _frames.Frames;

    public bool IsCaptureEnabled
    {
        get => _frames.IsCaptureEnabled;
        set
        {
            if (_frames.IsCaptureEnabled != value)
            {
                _frames.IsCaptureEnabled = value;
                OnPropertyChanged();
            }
        }
    }

    [ObservableProperty]
    private FrameRecord? _selectedFrame;

    [ObservableProperty]
    private string _frameCountText = "0 帧";

    [RelayCommand]
    private void Clear()
    {
        _frames.Clear();
        SelectedFrame = null;
    }

    private void OnFramesChanged(object? sender, NotifyCollectionChangedEventArgs e) => UpdateCount();

    private void UpdateCount() => FrameCountText = $"{Frames.Count} 帧";
}
