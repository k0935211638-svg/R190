using System;
using System.Threading;
using System.Threading.Tasks;
using ToroTech.Core.Domain;

namespace ToroTech.Core.Application
{
    /// <summary>
    /// Camera capture contract. Implemented by IDS-Camera-Pack, HikVision-Camera-Pack.
    /// </summary>
    public interface ICameraPort : IDeviceConnection
    {
        Task<Result<byte[]>> GrabAsync(CancellationToken ct = default);
        Task<Result> StartContinuousGrabAsync(CancellationToken ct = default);
        Task<Result> StopGrabAsync();
        event EventHandler<ImageCapturedEventArgs> ImageCaptured;
    }

    public class ImageCapturedEventArgs : EventArgs
    {
        public byte[] ImageData { get; }
        public int Width { get; }
        public int Height { get; }
        public DateTime Timestamp { get; }

        public ImageCapturedEventArgs(byte[] imageData, int width, int height)
        {
            ImageData = imageData;
            Width = width;
            Height = height;
            Timestamp = DateTime.Now;
        }
    }
}
