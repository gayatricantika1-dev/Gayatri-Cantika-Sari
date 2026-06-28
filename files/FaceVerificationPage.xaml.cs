using OpenCvSharp;
using BreatheGuard.Services;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace BreatheGuard.files;

/// <summary>
/// Face verification page — two modes:
/// 
///  isRegistration = true  (ENROLL)
///    • Collect ENROLL_SAMPLE_COUNT face descriptors over stable frames
///    • Average them into one reference descriptor
///    • Save to disk via FaceService
/// 
///  isRegistration = false  (VERIFY)
///    • Load stored reference descriptor for the user
///    • Each frame: extract descriptor → compute similarity vs reference
///    • Require STABLE_FRAMES_REQUIRED consecutive frames ≥ threshold
///    • Only then grant access — prevents a single lucky frame from passing
/// </summary>
public partial class FaceVerificationPage : ContentPage
{
    // ---- Dependencies ------------------------------------------------
    private readonly FaceService _faceService = new();

    // ---- Parameters --------------------------------------------------
    private readonly string _username;
    private readonly string _role;
    private readonly bool   _isRegistration;

    // ---- OpenCV ------------------------------------------------------
    private CascadeClassifier? _faceCascade;
    private VideoCapture?      _capture;

    // ---- State -------------------------------------------------------
    private bool   _isCapturing    = false;
    private bool   _isDone         = false;       // prevents double-navigation

    // Enroll: accumulate multiple samples then average
    private const int ENROLL_SAMPLE_COUNT = 15;   // frames to average for reference
    private List<float[]> _enrollSamples = new();

    // Verify: require N consecutive frames above threshold
    private int    _stableFrames     = 0;
    private double _lastSimilarity   = 0.0;
    private float[]? _referenceDescriptor = null;

    // ---- Cooldown: re-check only every N ms for performance ----------
    private const int FRAME_INTERVAL_MS = 80;     // ~12 fps analysis

    // -----------------------------------------------------------------------
    public FaceVerificationPage(string username, string role, bool isRegistration)
    {
        InitializeComponent();
        _username       = username;
        _role           = role;
        _isRegistration = isRegistration;

        InstructionLabel.Text    = isRegistration ? "Registrasi Wajah" : "Verifikasi Wajah";
        SubInstructionLabel.Text = isRegistration
            ? $"Kami akan menyimpan data wajah untuk akun: {username}"
            : $"Memverifikasi identitas: {username}";
    }

    // -----------------------------------------------------------------------
    // Lifecycle
    // -----------------------------------------------------------------------

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (!_isRegistration)
        {
            // Load reference BEFORE starting camera so it's ready
            _referenceDescriptor = _faceService.LoadFaceDescriptor(_username);
            if (_referenceDescriptor == null)
            {
                await ShowError("Data wajah tidak ditemukan untuk akun ini.\nSilakan daftar ulang atau hubungi admin.");
                return;
            }
        }

        await LoadCascadeClassifier();
        StartCamera();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        StopCamera();
    }

    // -----------------------------------------------------------------------
    // Camera setup
    // -----------------------------------------------------------------------

    private async Task LoadCascadeClassifier()
    {
        try
        {
            const string fileName = "haarcascade_frontalface_default.xml";
            string cacheFile = Path.Combine(FileSystem.CacheDirectory, fileName);

            if (!File.Exists(cacheFile))
            {
                using var stream    = await FileSystem.OpenAppPackageFileAsync(fileName);
                using var newStream = File.Create(cacheFile);
                await stream.CopyToAsync(newStream);
            }
            _faceCascade = new CascadeClassifier(cacheFile);
        }
        catch (Exception ex)
        {
            await ShowError("Gagal memuat model AI: " + ex.Message);
        }
    }

    private void StartCamera()
    {
        _capture = new VideoCapture(0);
        if (!_capture.IsOpened())
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                StatusLabel.Text      = "Kamera gagal diakses. Pastikan izin kamera sudah diberikan.";
                StatusLabel.TextColor = Colors.Red;
            });
            return;
        }

        _isCapturing = true;
        ScanLine.IsVisible = true;

        MainThread.BeginInvokeOnMainThread(() =>
            StatusLabel.Text = _isRegistration ? "Posisikan wajah dalam oval..." : "Memindai wajah..."
        );

        Task.Run(() => CaptureLoop());
    }

    private void StopCamera()
    {
        _isCapturing = false;
        _capture?.Release();
        _capture = null;
    }

    // -----------------------------------------------------------------------
    // Main capture loop (background thread)
    // -----------------------------------------------------------------------

    private void CaptureLoop()
    {
        if (_faceCascade == null) return;

        using var frame = new Mat();

        while (_isCapturing && !_isDone)
        {
            _capture!.Read(frame);
            if (frame.Empty())
            {
                Thread.Sleep(FRAME_INTERVAL_MS);
                continue;
            }

            // Membalik gambar secara horizontal agar bertindak seperti cermin (selfie mode)
            // Ini akan menyelesaikan masalah "kamera jelek / terbalik"
            Cv2.Flip(frame, frame, FlipMode.Y);

            // ---- 1. Face detection in grayscale --------------------------------
            using var gray = new Mat();
            Cv2.CvtColor(frame, gray, ColorConversionCodes.BGR2GRAY);
            Cv2.GaussianBlur(gray, gray, new OpenCvSharp.Size(3, 3), 0); // reduce noise

            // Stricter params: scaleFactor 1.15, minNeighbors 5, minSize 80x80
            // This reduces false positives (e.g. random objects detected as faces)
            var faces = _faceCascade.DetectMultiScale(
                image:          gray,
                scaleFactor:    1.15,
                minNeighbors:   5,
                flags:          HaarDetectionTypes.ScaleImage,
                minSize:        new OpenCvSharp.Size(80, 80),
                maxSize:        new OpenCvSharp.Size(400, 400)
            );

            // ---- 2. Process detections -----------------------------------------
            string uiStatus;
            double similarity = 0.0;

            if (faces.Length == 0)
            {
                // No face → reset stable-frame counter, keep existing similarity display
                _stableFrames  = 0;
                uiStatus       = "Wajah tidak terdeteksi — dekat kan kamera";
            }
            else if (faces.Length > 1)
            {
                // Multiple faces → reject, security concern
                _stableFrames  = 0;
                uiStatus       = "Terdeteksi lebih dari satu wajah — pastikan hanya satu orang";
            }
            else
            {
                // Exactly one face detected ✓
                var faceRect = faces[0];

                // Draw rectangle on display frame
                Cv2.Rectangle(frame, faceRect, Scalar.FromRgb(66, 165, 250), 2);

                // Crop face ROI from gray image
                using var faceRoi = new Mat(gray, faceRect);
                float[]? descriptor = _faceService.ExtractDescriptor(faceRoi);

                if (descriptor == null)
                {
                    uiStatus = "ROI wajah terlalu kecil, mundur sedikit...";
                }
                else
                {
                    // ---- 3. Prepare Image Bytes -----------------------------------------
                    byte[] imgBytes = frame.ToMemoryStream(".png").ToArray();

                    if (_isRegistration)
                    {
                        uiStatus = ProcessEnrollFrame(descriptor, imgBytes, faces.Length, out similarity);
                    }
                    else
                    {
                        uiStatus = ProcessVerifyFrame(descriptor, imgBytes, out similarity);
                    }
                }
            }

            // ---- 4. Update UI --------------------------------------------------
            byte[] displayImgBytes = frame.ToMemoryStream(".png").ToArray();
            
            // Fix CS1628: Create a local copy of the variable to capture in the lambda
            double displaySimilarity = similarity;
            string displayStatus = uiStatus;

            MainThread.BeginInvokeOnMainThread(async () =>
            {
                CameraFeed.Source = ImageSource.FromStream(() => new MemoryStream(imgBytes));
                StatusLabel.Text  = displayStatus;

                if (_isRegistration)
                {
                    int count = _enrollSamples.Count;
                    double pct = Math.Min((double)count / ENROLL_SAMPLE_COUNT * 100, 99);
                    SimilarityProgress.Progress = pct / 100.0;
                    SimilarityLabel.Text        = $"Sampel terkumpul: {count}/{ENROLL_SAMPLE_COUNT}";
                    FrameInfoLabel.Text         = count > 0
                        ? "Tetap diam — merekam fitur wajah..."
                        : "Arahkan wajah ke kamera";
                }
                else
                {
                    SimilarityProgress.Progress     = displaySimilarity / 100.0;
                    SimilarityProgress.ProgressColor = GetProgressColor(displaySimilarity);
                    SimilarityLabel.Text             = displaySimilarity > 0
                        ? $"Kemiripan: {displaySimilarity:F1}%  (min. {FaceService.VERIFY_THRESHOLD}%)"
                        : "Kemiripan: --";
                    FrameInfoLabel.Text              = _stableFrames > 0
                        ? $"Frame stabil: {_stableFrames}/{FaceService.STABLE_FRAMES_REQUIRED}"
                        : "";
                }
            });

            Thread.Sleep(FRAME_INTERVAL_MS);
        }
    }

    // -----------------------------------------------------------------------
    // Enroll logic
    // -----------------------------------------------------------------------

    private string ProcessEnrollFrame(float[] descriptor, byte[] imgBytes, int faceCount, out double similarity)
    {
        similarity = 0;
        _enrollSamples.Add(descriptor);

        if (_enrollSamples.Count >= ENROLL_SAMPLE_COUNT)
        {
            // Average all samples into one reference descriptor
            var reference = AverageDescriptors(_enrollSamples);
            _faceService.SaveFaceDescriptor(_username, reference);

            // Mark done — triggers navigation
            _isDone      = true;
            _isCapturing = false;

            MainThread.BeginInvokeOnMainThread(async () =>
            {
                try
                {
                    // Simpan juga foto pendaftaran wajah (PNG)
                    string appDataDir = FileSystem.AppDataDirectory;
                    string photoPath = System.IO.Path.Combine(appDataDir, $"face_enroll_{_username}.png");
                    System.IO.File.WriteAllBytes(photoPath, imgBytes);
                }
                catch (Exception ex)
                {
                    await App.Current.MainPage.DisplayAlert("Error Simpan Foto", ex.Message, "OK");
                }

                SimilarityProgress.Progress     = 1.0;
                SimilarityProgress.ProgressColor = Colors.LimeGreen;
                SimilarityLabel.Text             = "Data biometrik tersimpan ✓";
                StatusLabel.TextColor            = Colors.LimeGreen;
                StatusLabel.Text                 = "Registrasi wajah berhasil! Silakan login.";

                // Also mark in Preferences so we can fast-check if enrolled
                Preferences.Set($"face_enrolled_{_username}", true);

                await Task.Delay(2200);
                await Navigation.PopToRootAsync();
            });
        }

        return $"Merekam sampel wajah... ({_enrollSamples.Count}/{ENROLL_SAMPLE_COUNT})";
    }

    // -----------------------------------------------------------------------
    // Verify logic
    // -----------------------------------------------------------------------

    private string ProcessVerifyFrame(float[] probeDescriptor, byte[] imgBytes, out double similarity)
    {
        similarity = _faceService.ComputeSimilarity(probeDescriptor, _referenceDescriptor!);
        _lastSimilarity = similarity;

        if (similarity >= FaceService.VERIFY_THRESHOLD)
        {
            _stableFrames++;

            if (_stableFrames >= FaceService.STABLE_FRAMES_REQUIRED)
            {
                // Verified! — navigate only once
                if (!_isDone)
                {
                    _isDone      = true;
                    _isCapturing = false;

                    // Fix CS1628: Create local copy of 'out' parameter
                    double finalSimilarity = similarity;

                    MainThread.BeginInvokeOnMainThread(async () =>
                    {
                        SimilarityProgress.Progress     = finalSimilarity / 100.0;
                        SimilarityProgress.ProgressColor = Colors.LimeGreen;
                        SimilarityLabel.Text             = $"Kemiripan: {finalSimilarity:F1}% ✓";
                        StatusLabel.TextColor            = Colors.LimeGreen;
                        StatusLabel.Text                 = $"Wajah terverifikasi ({finalSimilarity:F1}%) — Membuka Dashboard...";

                        // Simpan foto login ke database
                        string appDataDir = FileSystem.AppDataDirectory;
                        string fileName = $"face_verify_{DateTime.Now:yyyyMMddHHmmss}.png";
                        string photoPath = System.IO.Path.Combine(appDataDir, fileName);
                        System.IO.File.WriteAllBytes(photoPath, imgBytes);

                        var db = new DatabaseService();
                        await db.SaveLoginHistoryAsync(new BreatheGuard.Models.LoginHistory
                        {
                            Tanggal = DateTime.Now,
                            Username = _username,
                            PhotoPath = photoPath
                        });

                        await Task.Delay(1800);
                        await Navigation.PushAsync(new MainDashboardPage(_role));
                        Navigation.RemovePage(this);
                    });
                }
                return $"Terverifikasi! Kemiripan {similarity:F1}%";
            }

            return $"Kemiripan {similarity:F1}% — Tahan diam ({_stableFrames}/{FaceService.STABLE_FRAMES_REQUIRED})...";
        }
        else
        {
            // Below threshold — reset counter (must be consistently above, not just sometimes)
            _stableFrames = 0;

            if (similarity > 40)
                return $"Sedang memverifikasi kemiripan wajah... ({similarity:F1}%)";
            else
                return $"Kemiripan rendah ({similarity:F1}%) — Wajah tidak dikenali";
        }
    }

    // -----------------------------------------------------------------------
    // Helpers
    // -----------------------------------------------------------------------

    /// <summary>
    /// Average multiple descriptors element-wise to produce a robust reference.
    /// </summary>
    private static float[] AverageDescriptors(List<float[]> samples)
    {
        int len    = samples[0].Length;
        var result = new float[len];
        foreach (var s in samples)
            for (int i = 0; i < len; i++)
                result[i] += s[i];
        for (int i = 0; i < len; i++)
            result[i] /= samples.Count;
        return result;
    }

    private static Color GetProgressColor(double similarity)
    {
        if (similarity >= FaceService.VERIFY_THRESHOLD) return Colors.LimeGreen;
        if (similarity >= 50)                           return Colors.Orange;
        return Colors.OrangeRed;
    }

    private async Task ShowError(string message)
    {
        await MainThread.InvokeOnMainThreadAsync(() =>
        {
            StatusLabel.Text      = message;
            StatusLabel.TextColor = Colors.Red;
            ScanLine.IsVisible    = false;
        });
    }
}
