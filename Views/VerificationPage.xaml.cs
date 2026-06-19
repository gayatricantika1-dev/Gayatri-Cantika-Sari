using OpenCvSharp;
using System.IO;
using System.Threading.Tasks;
using System.Threading;

namespace BreatheGuard.Views;

public partial class VerificationPage : ContentPage
{
    private string _role;
    private CascadeClassifier _faceCascade;
    private VideoCapture _capture;
    private bool _isCapturing;
    private bool _isAuthenticated;

    public VerificationPage(string role)
    {
        InitializeComponent();
        _role = role;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadCascadeClassifier();
        StartCamera();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _isCapturing = false;
        _capture?.Release();
    }

    private async Task LoadCascadeClassifier()
    {
        try
        {
            string fileName = "haarcascade_frontalface_default.xml";
            string cacheFile = Path.Combine(FileSystem.CacheDirectory, fileName);
            if (!File.Exists(cacheFile))
            {
                using var stream = await FileSystem.OpenAppPackageFileAsync(fileName);
                using var newStream = File.Create(cacheFile);
                await stream.CopyToAsync(newStream);
            }
            _faceCascade = new CascadeClassifier(cacheFile);
        }
        catch (Exception ex)
        {
            StatusLabel.Text = "Error load XML: " + ex.Message;
        }
    }

    private void StartCamera()
    {
        _capture = new VideoCapture(0); // 0 is default camera
        if (_capture.IsOpened())
        {
            _isCapturing = true;
            StatusLabel.Text = "Mendeteksi wajah...";
            Task.Run(() => CaptureLoop());
        }
        else
        {
            StatusLabel.Text = "Kamera tidak ditemukan.";
        }
    }

    private int _faceFramesDetected = 0;
    private const int RequiredFrames = 10; // Butuh 10 frame mendeteksi wajah agar dianggap valid

    private async void CaptureLoop()
    {
        using var frame = new Mat();
        while (_isCapturing && !_isAuthenticated)
        {
            _capture.Read(frame);
            if (!frame.Empty())
            {
                // Detect Face
                using var gray = new Mat();
                Cv2.CvtColor(frame, gray, ColorConversionCodes.BGR2GRAY);
                var faces = _faceCascade.DetectMultiScale(gray, 1.1, 3); 

                if (faces.Length > 0)
                {
                    _faceFramesDetected++;
                    foreach (var face in faces)
                    {
                        Cv2.Rectangle(frame, face, Scalar.Green, 2);
                    }
                    
                    if (_faceFramesDetected >= RequiredFrames)
                    {
                        _isAuthenticated = true; // Verifikasi berhasil jika mendeteksi wajah konsisten
                    }
                }
                else
                {
                    _faceFramesDetected = 0; // Reset jika wajah hilang
                }

                var imageBytes = frame.ToMemoryStream(".jpg").ToArray();
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    CameraFeed.Source = ImageSource.FromStream(() => new MemoryStream(imageBytes));
                    
                    if (_isAuthenticated)
                    {
                        StatusLabel.Text = "Wajah terverifikasi! Membuka Dashboard...";
                        StatusLabel.TextColor = Colors.LimeGreen;
                        _isCapturing = false;
                        _capture.Release();
                        
                        // Jeda 2 detik agar pengguna sempat melihat kotak hijau di wajahnya
                        await Task.Delay(2000); 
                        
                        await Navigation.PushAsync(new DashboardPage(_role));
                        Navigation.RemovePage(this);
                    }
                    else if (_faceFramesDetected > 0)
                    {
                        StatusLabel.Text = $"Memindai... ({_faceFramesDetected * 10}%)";
                    }
                });
            }
            Thread.Sleep(30);
        }
    }
}
