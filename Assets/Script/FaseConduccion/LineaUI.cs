using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Línea de la interfaz (vectorial: nítida a cualquier tamaño). Los puntos van de 0 a 1 sobre su rectángulo;
// un punto NaN corta la línea
public class LineaUI : MaskableGraphic
{
    public List<Vector2> Puntos;
    public float Grosor = 3f;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (Puntos == null || Puntos.Count < 2) return;

        Rect r = rectTransform.rect;
        float medio = Grosor * 0.5f;
        UIVertex v = UIVertex.simpleVert;
        v.color = color;

        for (int i = 1; i < Puntos.Count; i++)
        {
            Vector2 ua = Puntos[i - 1], ub = Puntos[i];
            if (float.IsNaN(ua.x) || float.IsNaN(ub.x)) continue;

            Vector2 a = new Vector2(r.xMin + ua.x * r.width, r.yMin + ua.y * r.height);
            Vector2 b = new Vector2(r.xMin + ub.x * r.width, r.yMin + ub.y * r.height);
            Vector2 d = b - a;
            if (d.sqrMagnitude < 0.0001f) continue;
            d.Normalize();
            Vector2 lado = new Vector2(-d.y, d.x) * medio;
            Vector2 alargo = d * medio;   // se solapan un poco en las curvas: sin huecos en las juntas

            int baseIndice = vh.currentVertCount;
            v.position = a - alargo - lado; vh.AddVert(v);
            v.position = a - alargo + lado; vh.AddVert(v);
            v.position = b + alargo + lado; vh.AddVert(v);
            v.position = b + alargo - lado; vh.AddVert(v);
            vh.AddTriangle(baseIndice, baseIndice + 1, baseIndice + 2);
            vh.AddTriangle(baseIndice, baseIndice + 2, baseIndice + 3);
        }
    }
}
