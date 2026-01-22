using System.Collections.Generic;
using TMPro;
using Unity.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public class ARObjectTracker : MonoBehaviour
{
    public AROcclusionManager occlusionManager;
    public ARAnchorManager anchorManager;
    [SerializeField] private TextMeshProUGUI debug;
    public Camera arCamera;
    public GameObject prefab;
    public async void IntatiateCube(float xMin, float yMin, float xMax, float yMax)
    {
        Vector2 screenCenter = new Vector2(
            ((xMin + xMax) * 0.5f) * Screen.width,
            (1f - (yMin + yMax) * 0.5f) * Screen.height);

        if (!TryGetWorldPosition(screenCenter, out Vector3 pos))
            return;

        // Espera tracking estabilizar
        var anchorResult = await anchorManager.TryAddAnchorAsync(
            new Pose(pos, Quaternion.identity));

        if (anchorResult.status.IsSuccess())
        {
            debug.text = $"Instantiating object at {pos}";
            Instantiate(prefab, anchorResult.value.transform);
        }
        else
        {
            debug.text = $"Failed to create anchor at {pos}: {anchorResult.status}";
        }
    }

    public bool TryGetWorldPosition(Vector2 screenPos, out Vector3 worldPos)
    {
        worldPos = Vector3.zero;

        if (occlusionManager == null || arCamera == null)
            return false;

        if (!occlusionManager.TryAcquireEnvironmentDepthCpuImage(out XRCpuImage depthImage))
        {
            debug.text = $"Instantiating object at {depthImage}";
            return false;
        }

        using (depthImage)
        {
            float u = screenPos.x / Screen.width;
            float v = 1f - (screenPos.y / Screen.height);

            int cx = Mathf.RoundToInt(u * depthImage.width);
            int cy = Mathf.RoundToInt(v * depthImage.height);

            cx = Mathf.Clamp(cx, 1, depthImage.width - 2);
            cy = Mathf.Clamp(cy, 1, depthImage.height - 2);

            float[] depths = new float[9];
            int count = 0;

            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = cx + dx;
                    int y = cy + dy;

                    var cp = new XRCpuImage.ConversionParams
                    {
                        inputRect = new RectInt(x, y, 1, 1),
                        outputDimensions = new Vector2Int(1, 1),
                        outputFormat = depthImage.format == XRCpuImage.Format.DepthUint16
                            ? TextureFormat.R16
                            : TextureFormat.RFloat,
                        transformation = XRCpuImage.Transformation.None
                    };

                    var buffer = new NativeArray<byte>(
                        depthImage.GetConvertedDataSize(cp),
                        Allocator.Temp);

                    depthImage.Convert(cp, buffer);

                    float d;
                    if (depthImage.format == XRCpuImage.Format.DepthUint16)
                        d = buffer.Reinterpret<ushort>(sizeof(ushort))[0] * 0.001f;
                    else
                        d = buffer.Reinterpret<float>(sizeof(float))[0];

                    buffer.Dispose();

                    if (d > 0.2f && d < 8f && !float.IsNaN(d))
                        depths[count++] = d;
                }
            }

            if (count == 0)
            {
                debug.text = "No valid depth";
                return false;
            }

            System.Array.Sort(depths, 0, count);
            float depthMeters = depths[count / 2]; // mediana

            Ray ray = arCamera.ScreenPointToRay(screenPos);
            worldPos = ray.origin + ray.direction * depthMeters;

            Debug.DrawRay(ray.origin, ray.direction * depthMeters, Color.green, 1f);

            debug.text =
                $"Depth: {depthMeters:F2}m\n" +
                $"WorldPos: {worldPos}";

            return true;
        }
    }
}
