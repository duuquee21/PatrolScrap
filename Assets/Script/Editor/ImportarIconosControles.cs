#if UNITY_EDITOR
using UnityEditor;

// Los iconos de teclas y botones (copiados del paquete de Kenney a Resources/UI_Controles) se importan solos
// como Sprite, para poder cargarlos desde código. Si añades otro PNG a esa carpeta, también.
public class ImportarIconosControles : AssetPostprocessor
{
    private const string Carpeta = "Assets/Resources/UI_Controles/";

    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Carpeta)) return;

        TextureImporter importador = (TextureImporter)assetImporter;
        importador.textureType = TextureImporterType.Sprite;
        importador.spriteImportMode = SpriteImportMode.Single;
        importador.alphaIsTransparency = true;
        importador.mipmapEnabled = true;       // se ven a 30-40 px: con mipmaps no salen dientes
        importador.wrapMode = UnityEngine.TextureWrapMode.Clamp;
        importador.textureCompression = TextureImporterCompression.Uncompressed;
    }
}
#endif
