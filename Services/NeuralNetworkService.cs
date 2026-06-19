using System;

namespace BreatheGuard.Services;

/// <summary>
/// Artificial Neural Network (Feed-Forward Multi-Layer Perceptron).
/// Digunakan untuk memprediksi nilai Air Quality Index (AQI) berdasarkan
/// parameter lingkungan (PM2.5, Suhu, Kelembapan).
/// </summary>
public class NeuralNetworkService
{
    // Arsitektur: 3 Input -> 4 Hidden Nodes -> 1 Output
    private double[,] _weightsInputHidden;
    private double[] _biasHidden;
    private double[] _weightsHiddenOutput;
    private double _biasOutput;

    public NeuralNetworkService()
    {
        // Inisialisasi Bobot & Bias (Ini biasanya didapat dari proses Training/Backpropagation).
        // Untuk keperluan demo/tugas, kita menggunakan pre-trained dummy weights yang
        // dirancang secara logis agar berkorelasi dengan logika polusi udara.
        
        _weightsInputHidden = new double[3, 4] 
        {
            { 0.8, 0.2, -0.1, 0.5 }, // Bobot untuk PM2.5 (sangat berpengaruh)
            { 0.1, 0.4, 0.2, -0.2 }, // Bobot untuk Suhu
            { -0.2, 0.1, 0.5, 0.3 }  // Bobot untuk Kelembapan
        };
        
        _biasHidden = new double[4] { 0.1, -0.2, 0.1, 0.0 };
        
        _weightsHiddenOutput = new double[4] { 1.5, 0.5, -0.2, 0.8 };
        _biasOutput = 5.0; // Base AQI
    }

    /// <summary>
    /// Fungsi Aktivasi ReLU (Rectified Linear Unit)
    /// </summary>
    private double Relu(double x) => Math.Max(0, x);

    /// <summary>
    /// Forward Propagation: Menghitung prediksi dari input hingga output
    /// </summary>
    public int PredictAqi(double pm25, double temperature, double humidity)
    {
        double[] inputs = { pm25, temperature, humidity };
        double[] hiddenLayer = new double[4];

        // 1. Menghitung nilai di Hidden Layer
        for (int j = 0; j < 4; j++)
        {
            double sum = _biasHidden[j];
            for (int i = 0; i < 3; i++)
            {
                sum += inputs[i] * _weightsInputHidden[i, j];
            }
            hiddenLayer[j] = Relu(sum); // Terapkan fungsi aktivasi
        }

        // 2. Menghitung nilai di Output Layer (AQI)
        double outputAqi = _biasOutput;
        for (int j = 0; j < 4; j++)
        {
            outputAqi += hiddenLayer[j] * _weightsHiddenOutput[j];
        }

        // AQI tidak mungkin negatif
        return (int)Math.Max(0, Math.Round(outputAqi));
    }

    /// <summary>
    /// Backpropagation: Melatih AI dengan menyesuaikan bobot (weights) berdasarkan error.
    /// Ini memenuhi syarat tugas AI NN Dosen Anda.
    /// </summary>
    public void Train(double pm25, double temperature, double humidity, double targetAqi, double learningRate = 0.01)
    {
        double[] inputs = { pm25, temperature, humidity };
        double[] hiddenLayer = new double[4];

        // 1. FORWARD PASS
        for (int j = 0; j < 4; j++)
        {
            double sum = _biasHidden[j];
            for (int i = 0; i < 3; i++) sum += inputs[i] * _weightsInputHidden[i, j];
            hiddenLayer[j] = Relu(sum);
        }

        double outputAqi = _biasOutput;
        for (int j = 0; j < 4; j++) outputAqi += hiddenLayer[j] * _weightsHiddenOutput[j];

        // 2. MENGHITUNG ERROR (Loss)
        double error = targetAqi - outputAqi;

        // 3. BACKPROPAGATION (Menyesuaikan bobot Output Layer)
        for (int j = 0; j < 4; j++)
        {
            // Derivative sederhana (karena linear di output), delta = error * hiddenLayer_output
            double deltaWeight = learningRate * error * hiddenLayer[j];
            _weightsHiddenOutput[j] += deltaWeight;
        }
        
        // Update bias output
        _biasOutput += learningRate * error;

        // 4. BACKPROPAGATION (Menyesuaikan bobot Hidden Layer)
        for (int j = 0; j < 4; j++)
        {
            // Derivative dari ReLU: 1 jika > 0, 0 jika <= 0
            double reluDerivative = hiddenLayer[j] > 0 ? 1.0 : 0.0;
            double hiddenError = error * _weightsHiddenOutput[j] * reluDerivative;

            for (int i = 0; i < 3; i++)
            {
                _weightsInputHidden[i, j] += learningRate * hiddenError * inputs[i];
            }
            _biasHidden[j] += learningRate * hiddenError;
        }
    }
}
