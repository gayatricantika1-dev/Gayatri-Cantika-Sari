using OpenCvSharp;
using System.IO;

namespace BreatheGuard.Services;

/// <summary>
/// Handles face enrollment (save) and verification (compare) using
/// Local Binary Pattern (LBP) histogram + Chi-Square distance.
/// 
/// Why LBP?
/// - Works on grayscale, no GPU needed
/// - Very fast on mobile hardware
/// - Robust against lighting changes compared to raw pixel comparison
/// 
/// Flow:
///   Register  → ExtractLbpHistogram() → SaveFaceData()
///   Login     → ExtractLbpHistogram() → LoadFaceData() → ComputeSimilarity()
/// </summary>
public class FaceService
{
    // ----- tuneable constants -----
    private const int LBP_GRID_X    = 8;   // horizontal cells
    private const int LBP_GRID_Y    = 8;   // vertical cells
    private const int BINS_PER_CELL = 59;  // uniform LBP patterns (8-bit)
    private const int HISTOGRAM_LEN = LBP_GRID_X * LBP_GRID_Y * BINS_PER_CELL;

    // Minimum similarity % required to pass (0-100)
    public const double VERIFY_THRESHOLD = 60.0;

    // How many frames must stay above threshold before we accept
    public const int STABLE_FRAMES_REQUIRED = 8;

    // -----------------------------------------------------------------------
    // PUBLIC API
    // -----------------------------------------------------------------------

    /// <summary>
    /// Extract a normalised LBP histogram from a face ROI (grayscale Mat).
    /// Returns null if the image is too small or empty.
    /// </summary>
    public float[]? ExtractDescriptor(Mat grayFaceRoi)
    {
        if (grayFaceRoi == null || grayFaceRoi.Empty()) return null;

        // Resize to fixed size so histograms are always comparable
        using var resized = new Mat();
        Cv2.Resize(grayFaceRoi, resized, new OpenCvSharp.Size(128, 128));

        // Equalise histogram to normalise brightness/contrast
        using var equalised = new Mat();
        Cv2.EqualizeHist(resized, equalised);

        return ComputeGridLbpHistogram(equalised);
    }

    /// <summary>
    /// Persist the face descriptor to app data directory as binary file.
    /// File name: face_<username>.bin
    /// </summary>
    public void SaveFaceDescriptor(string username, float[] descriptor)
    {
        string path = GetDescriptorPath(username);
        using var fs = File.Create(path);
        using var bw = new BinaryWriter(fs);
        bw.Write(descriptor.Length);
        foreach (var v in descriptor) bw.Write(v);
    }

    /// <summary>
    /// Load persisted face descriptor. Returns null if not enrolled.
    /// </summary>
    public float[]? LoadFaceDescriptor(string username)
    {
        string path = GetDescriptorPath(username);
        if (!File.Exists(path)) return null;

        using var fs = File.OpenRead(path);
        using var br = new BinaryReader(fs);
        int len = br.ReadInt32();
        var data = new float[len];
        for (int i = 0; i < len; i++) data[i] = br.ReadSingle();
        return data;
    }

    /// <summary>
    /// Returns whether a descriptor file exists for the given user.
    /// </summary>
    public bool IsEnrolled(string username)
        => File.Exists(GetDescriptorPath(username));

    /// <summary>
    /// Compute similarity [0, 100] between two LBP descriptors.
    /// Uses Chi-Square distance, converted to a percentage.
    /// 
    /// Chi-Square: χ² = Σ (hi - ri)² / (hi + ri + ε)
    /// Lower distance = more similar.
    /// We convert to [0,100] via: similarity = 100 * exp(-k * χ²)
    /// k=0.5 calibrated empirically for 128x128 LBP grid.
    /// </summary>
    public double ComputeSimilarity(float[] probe, float[] reference)
    {
        if (probe.Length != reference.Length)
            throw new ArgumentException("Descriptor length mismatch");

        double chiSquare = 0.0;
        for (int i = 0; i < probe.Length; i++)
        {
            double h = probe[i];
            double r = reference[i];
            double denom = h + r + 1e-10;
            chiSquare += (h - r) * (h - r) / denom;
        }

        // Map distance to [0, 100] — the lower the distance, the higher the score
        // Kita menggunakan k=0.04 agar lebih toleran terhadap sedikit pergeseran wajah/cahaya
        double similarity = 100.0 * Math.Exp(-0.04 * chiSquare);
        return Math.Round(similarity, 1);
    }

    // -----------------------------------------------------------------------
    // PRIVATE HELPERS
    // -----------------------------------------------------------------------

    /// <summary>
    /// Compute a grid-based uniform LBP histogram.
    /// The image is divided into LBP_GRID_X * LBP_GRID_Y cells.
    /// Each cell produces a normalised histogram of uniform LBP codes.
    /// All cell histograms are concatenated into one feature vector.
    /// </summary>
    private float[] ComputeGridLbpHistogram(Mat gray)
    {
        int cellW = gray.Cols / LBP_GRID_X;
        int cellH = gray.Rows / LBP_GRID_Y;
        var descriptor = new float[HISTOGRAM_LEN];
        int offset = 0;

        for (int gy = 0; gy < LBP_GRID_Y; gy++)
        {
            for (int gx = 0; gx < LBP_GRID_X; gx++)
            {
                var roi = new OpenCvSharp.Rect(gx * cellW, gy * cellH, cellW, cellH);
                using var cell = gray[roi];
                var hist = ComputeLbpHistogram(cell);

                // Normalise so each cell contributes equally regardless of size
                float sum = hist.Sum() + 1e-10f;
                for (int b = 0; b < hist.Length; b++)
                    descriptor[offset + b] = hist[b] / sum;

                offset += BINS_PER_CELL;
            }
        }
        return descriptor;
    }

    /// <summary>
    /// Classic 8-neighbourhood uniform LBP.
    /// Returns a 59-bin histogram (58 uniform patterns + 1 non-uniform bin).
    /// </summary>
    private float[] ComputeLbpHistogram(Mat cell)
    {
        var hist = new float[BINS_PER_CELL];
        int rows = cell.Rows;
        int cols = cell.Cols;

        // Neighbour offsets for 8-point LBP (clockwise from top-left)
        int[] dy = { -1, -1, -1,  0,  1,  1,  1,  0 };
        int[] dx = { -1,  0,  1,  1,  1,  0, -1, -1 };

        for (int y = 1; y < rows - 1; y++)
        {
            for (int x = 1; x < cols - 1; x++)
            {
                byte center = cell.At<byte>(y, x);
                byte code = 0;

                for (int n = 0; n < 8; n++)
                {
                    byte neighbour = cell.At<byte>(y + dy[n], x + dx[n]);
                    if (neighbour >= center)
                        code |= (byte)(1 << n);
                }

                int bin = UniformLbpBin(code);
                hist[bin]++;
            }
        }
        return hist;
    }

    /// <summary>
    /// Map an 8-bit LBP code to a uniform pattern bin (0-57) or bin 58 (non-uniform).
    /// A pattern is uniform if the circular bitstring has at most 2 transitions (0→1 or 1→0).
    /// </summary>
    private static readonly int[] _uniformTable = BuildUniformTable();

    private static int[] BuildUniformTable()
    {
        var table = new int[256];
        int uniformBin = 0;
        for (int code = 0; code < 256; code++)
        {
            // Count 0→1 and 1→0 transitions in circular bitstring
            int transitions = 0;
            for (int b = 0; b < 8; b++)
            {
                int cur  = (code >> b) & 1;
                int next = (code >> ((b + 1) % 8)) & 1;
                if (cur != next) transitions++;
            }
            table[code] = (transitions <= 2) ? uniformBin++ : 58;
        }
        return table;
    }

    private int UniformLbpBin(byte code) => _uniformTable[code];

    private string GetDescriptorPath(string username)
        => Path.Combine(FileSystem.AppDataDirectory, $"face_{username}.bin");
}
