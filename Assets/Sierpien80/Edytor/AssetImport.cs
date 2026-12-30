using UnityEditor;
using UnityEngine;

namespace Sierpien80.Edytor
{
    /// <summary>Ustawienia wczytywania zasobów wynikają z folderu, więc nikt nie musi ich klikać.</summary>
    public sealed class AssetImport : AssetPostprocessor
    {
        private const string Root = "Assets/Sierpien80/Resources/";

        public override uint GetVersion() => 5;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root))
            {
                return;
            }
            var importer = (TextureImporter)assetImporter;
            string name = assetPath.Substring(Root.Length);
            bool isMaterial = name.StartsWith("Materialy/");
            bool isNoise = name.StartsWith("Materialy/szum");
            bool isGround = name.StartsWith("Rysunki/ziemia/");
            importer.textureType = TextureImporterType.Default;
            // Bez tego nowy plik bez zapisanych ustawień wczytuje się jako tekstura sześcienna.
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.sRGBTexture = !isMaterial;
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = false;
            importer.isReadable = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = isMaterial ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.filterMode = isMaterial && !isNoise ? FilterMode.Bilinear : FilterMode.Trilinear;
            importer.anisoLevel = isGround ? 4 : isMaterial ? 1 : 2;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = !isMaterial && !isGround;
            importer.maxTextureSize = isMaterial ? 512 : 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.compressionQuality = 50;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = isMaterial ? 512 : 2048,
                // Napisy i szumy potrzebują dokładniejszego zapisu: na nich od razu widać kwadraciki.
                format = (isMaterial && !isNoise) || isGround ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_4x4,
                compressionQuality = 50,
            });
        }

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Root))
            {
                return;
            }
            var importer = (AudioImporter)assetImporter;
            bool isSpeech = assetPath.Contains("/mowa/");
            bool isLoop = assetPath.Contains("/tlo/");
            bool isShort = !isSpeech && !isLoop;
            // Pliki są już jednokanałowe. Ta opcja zmieniłaby ich głośność.
            importer.forceToMono = false;
            importer.loadInBackground = false;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = isShort ? AudioClipLoadType.DecompressOnLoad : AudioClipLoadType.CompressedInMemory;
            // Pętle muszą się zaczynać i kończyć co do próbki, dlatego nie używają MP3.
            settings.compressionFormat = assetPath.Contains("/silnik/") ? AudioCompressionFormat.PCM : isShort ? AudioCompressionFormat.ADPCM : AudioCompressionFormat.Vorbis;
            settings.quality = isSpeech ? 0.85f : 0.6f;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
        }
    }
}
