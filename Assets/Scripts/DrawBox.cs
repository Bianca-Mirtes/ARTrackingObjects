using UnityEngine;

public class DrawBox : MonoBehaviour
{
    private float radius = 2f;
    public Material lineMaterial; // material emissivo para a linha

    private LineRenderer lr;

    private void Start()
    {
        lr = GetComponent<LineRenderer>();
        lr.loop = true;
        lr.widthMultiplier = 0.05f;

        if (lineMaterial != null) lr.material = lineMaterial;
    }
    public void DrawBoxUV(float xMin, float yMin, float xMax, float yMax)
    {
        // API → Unity (inverte Y)
        float uMin = xMin;
        float uMax = xMax;

        float vMin = 1f - yMin; // canto inferior esquerdo vira V alto
        float vMax = 1f - yMax; // canto superior direito vira V baixo

        // Corrige ordem após inversão
        float v0 = Mathf.Min(vMin, vMax);
        float v1 = Mathf.Max(vMin, vMax);

        // Cantos em UV equiretangular
        Vector2 uvBL = new Vector2(uMin, v0);
        Vector2 uvTL = new Vector2(uMin, v1);
        Vector2 uvTR = new Vector2(uMax, v1);
        Vector2 uvBR = new Vector2(uMax, v0);

        Vector3 camPos = Camera.main.transform.position;

        Vector3 pBL = camPos + UVToDir(uvBL) * radius;
        Vector3 pTL = camPos + UVToDir(uvTL) * radius;
        Vector3 pTR = camPos + UVToDir(uvTR) * radius;
        Vector3 pBR = camPos + UVToDir(uvBR) * radius;

        lr.positionCount = 5;
        lr.SetPositions(new Vector3[]
        { pBL, pTL, pTR, pBR, pBL
        });
    }

    // Converte UV equiretangular -> direção no mundo
    private Vector3 UVToDir(Vector2 uv)
    {
        float lon = (uv.x - 0.5f) * 2f * Mathf.PI;
        float lat = (0.5f - uv.y) * Mathf.PI;

        float x = Mathf.Cos(lat) * Mathf.Cos(lon);
        float y = Mathf.Sin(lat);
        float z = Mathf.Cos(lat) * Mathf.Sin(lon);

        Vector3 dir = new Vector3(-x, y, -z); // reverter alinhamento
        return dir.normalized;
    }
}
