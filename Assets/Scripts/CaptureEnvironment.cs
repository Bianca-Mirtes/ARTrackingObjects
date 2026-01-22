using System;
using System.Collections;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using TMPro;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public class CaptureEnvironment : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI debug;

    [Header("AR Camera")]
    public ARCameraManager arCameraManager;

    [SerializeField] private Material sharpenMaterial;

    public void OnCaptureAndRunInference(string descrip)
    {
        CaptureAndSend(descrip);
    }

    public async void CaptureAndSend(string descrip)
    {
        if (arCameraManager == null || !arCameraManager.TryAcquireLatestCpuImage(out XRCpuImage cpuImage))
            return;

        using (cpuImage)
        {
            var nativeWidth = cpuImage.width;
            var nativeHeight = cpuImage.height;

            var conversionParams = new XRCpuImage.ConversionParams
            {
                inputRect = new RectInt(0, 0, nativeWidth, nativeHeight),
                outputDimensions = new Vector2Int(nativeWidth, nativeHeight),
                outputFormat = TextureFormat.RGBA32,
                transformation = XRCpuImage.Transformation.MirrorX
            };

            int size = cpuImage.GetConvertedDataSize(conversionParams);
            var buffer = new NativeArray<byte>(size, Allocator.Temp);

            // Converte imagem da câmera para formato legível pela CPU
            cpuImage.Convert(conversionParams, buffer);

            // Cria textura com resolução aumentada
            var cameraTexture = new Texture2D(
                conversionParams.outputDimensions.x,
                conversionParams.outputDimensions.y,
                conversionParams.outputFormat,
                false
            );

            cameraTexture.LoadRawTextureData(buffer);
            cameraTexture.filterMode = FilterMode.Bilinear;
            cameraTexture.Apply();

            buffer.Dispose();

            // Upscale por RenderTexture para aumentar a nitidez
            Texture2D upscaled = UpscaleTexture(cameraTexture, 3);

            // Corrige rotação
            Texture2D rotated = RotateTexture(upscaled);

            // Sharpen extra via CPU (melhora brilho mais contraste)
            //Texture2D sharpened = SharpenAndContrast(rotated, 0.3f, 1.3f);
            Texture2D sharpened = UnsharpMask(rotated, 1.5f, 0.05f); // você pode ajustar

            await SendImageToAPI(sharpened, descrip);
        }
    }

     public async Task SendImageToAPI(Texture2D image, string description)
    {
        // Remove alpha antes de codificar
        Texture2D rgbTex = new Texture2D(
            image.width,
            image.height,
            TextureFormat.RGB24,
            false
        );

        rgbTex.SetPixels(image.GetPixels());
        rgbTex.Apply();

        byte[] jpgBytes = rgbTex.EncodeToJPG(90);
        string base64Image = Convert.ToBase64String(jpgBytes);

        /*File.WriteAllBytes(
            Application.persistentDataPath + "/debug.jpg",
            jpgBytes
        );*/

        Debug.Log("Base64 length: " + base64Image.Length);

        Destroy(rgbTex);

        await FindFirstObjectByType<ApiConnection>().Main(base64Image, description, debug);
    }

    Texture2D UpscaleTexture(Texture2D source, int upscaleFactor)
    {
        int upscaleWidth = source.width * upscaleFactor;
        int upscaleHeight = source.height * upscaleFactor;

        RenderTexture rt = new RenderTexture(upscaleWidth, upscaleHeight, 0);
        rt.filterMode = FilterMode.Point;

        // Passa a textura para o shader de sharpening
        sharpenMaterial.SetFloat("_SharpenStrength", 0.5f); // ajuste entre 0 e 1

        Graphics.Blit(source, rt, sharpenMaterial);

        RenderTexture.active = rt;

        Texture2D result = new Texture2D(upscaleWidth, upscaleHeight, TextureFormat.RGBA32, false);
        result.ReadPixels(new Rect(0, 0, upscaleWidth, upscaleHeight), 0, 0);
        result.Apply();

        RenderTexture.active = null;
        rt.Release();

        return result;
    }

    Texture2D BlurTexture(Texture2D source, int blurSize)
    {
        Texture2D blurred = new Texture2D(source.width, source.height);
        Color[] pixels = source.GetPixels();

        for (int y = 0; y < source.height; y++)
        {
            for (int x = 0; x < source.width; x++)
            {
                Color avg = Color.black;
                int blurPixelCount = 0;

                for (int ky = -blurSize; ky <= blurSize; ky++)
                {
                    int py = Mathf.Clamp(y + ky, 0, source.height - 1);

                    for (int kx = -blurSize; kx <= blurSize; kx++)
                    {
                        int px = Mathf.Clamp(x + kx, 0, source.width - 1);
                        avg += source.GetPixel(px, py);
                        blurPixelCount++;
                    }
                }

                avg /= blurPixelCount;
                blurred.SetPixel(x, y, avg);
            }
        }

        blurred.Apply();
        return blurred;
    }

    Texture2D RotateTexture(Texture2D originalTexture)
    {
        int width = originalTexture.width;
        int height = originalTexture.height;

        Texture2D rotatedTexture = new Texture2D(height, width, originalTexture.format, false);

        Color32[] originalPixels = originalTexture.GetPixels32();
        Color32[] rotatedPixels = new Color32[originalPixels.Length];

        for (int x = 0; x < width; ++x)
        {
            for (int y = 0; y < height; ++y)
            {
                rotatedPixels[y + (width - 1 - x) * height] = originalPixels[x + y * width];
            }
        }

        rotatedTexture.SetPixels32(rotatedPixels);
        rotatedTexture.Apply();
        return rotatedTexture;
    }

    Texture2D UnsharpMask(Texture2D input, float amount = 1.5f, float threshold = 0.05f)
    {
        Texture2D blurred = BlurTexture(input, 1); // blurSize = 1 é ideal para texto
        Texture2D result = new Texture2D(input.width, input.height);

        for (int y = 0; y < input.height; y++)
        {
            for (int x = 0; x < input.width; x++)
            {
                Color original = input.GetPixel(x, y);
                Color blurredPixel = blurred.GetPixel(x, y);
                Color diff = original - blurredPixel;

                // Aplica threshold para não amplificar ruído
                if (Mathf.Abs(diff.r) < threshold) diff.r = 0;
                if (Mathf.Abs(diff.g) < threshold) diff.g = 0;
                if (Mathf.Abs(diff.b) < threshold) diff.b = 0;

                Color final = original + diff * amount;
                final.a = 1;
                result.SetPixel(x, y, final);
            }
        }

        result.Apply();
        return result;
    }
}
