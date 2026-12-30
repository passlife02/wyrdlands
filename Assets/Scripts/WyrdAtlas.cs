using UnityEngine;

/// <summary>Art direction for the six biomes of the generated continent.</summary>
[System.Serializable]
public class WyrdRealm
{
    public string name;
    public string english;
    public string motto;
    public Color accent;
    public Color skyTop;
    public Color skyMid;
    public Color skyBottom;
    public Color cloudColor;
    public Color sunColor;
    public Color ambientSky;
    public Color ambientEquator;
    public Color ambientGround;
    public Color fogColor;
    public Vector3 sunEuler;
    public float sunIntensity;
    public float fogDensity;
    public float cloudAmount;
}

public static class WyrdAtlas
{
    public const int Ocean = 6;
    public const string Title = "WYRDLANDS";
    public const string Subtitle = "荒野纪行 · FIELD NOTES";

    public static Color Hex(int rgb)
    {
        return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
    }

    static WyrdRealm R(string name, string english, string motto, int accent,
        int skyTop, int skyMid, int skyBottom, int cloud, Vector3 sunEuler, int sunColor, float sunIntensity,
        int ambSky, int ambEq, int ambGround, int fogColor, float fogDensity, float cloudAmount)
    {
        return new WyrdRealm
        {
            name = name, english = english, motto = motto, accent = Hex(accent),
            skyTop = Hex(skyTop), skyMid = Hex(skyMid), skyBottom = Hex(skyBottom), cloudColor = Hex(cloud),
            sunEuler = sunEuler, sunColor = Hex(sunColor), sunIntensity = sunIntensity,
            ambientSky = Hex(ambSky), ambientEquator = Hex(ambEq), ambientGround = Hex(ambGround),
            fogColor = Hex(fogColor), fogDensity = fogDensity, cloudAmount = cloudAmount
        };
    }

    public static readonly WyrdRealm[] Realms =
    {
        R("雨声谷", "RAINWOOD HOLLOW", "雾从冷杉林深处漫上来，靴底陷进湿润的苔藓。", 0xa9b89a,
            0x2d5a80, 0x78a2b3, 0xd5d4bb, 0xe6e5dc, new Vector3(17f, -32f, 0f), 0xffedc4, 1.00f,
            0x8fa4a4, 0x596f60, 0x28332a, 0x829b91, 0.0023f, 0.57f),
        R("琥珀松林", "AMBERWOOD PINES", "树脂在树皮上凝成琥珀，风穿过松针像远处的潮声。", 0xc7b07a,
            0x2d5d86, 0x83aabb, 0xe9cba1, 0xf3e3c8, new Vector3(16f, -55f, 0f), 0xffd99a, 0.95f,
            0x8b9f99, 0x686350, 0x302b20, 0x91a096, 0.0022f, 0.48f),
        R("黑水沼泽", "BLACKWATER MIRE", "黑水没有倒影。只有垂下来的枝条，和水面偶尔的涟漪。", 0x8aa79b,
            0x304b5a, 0x65847f, 0xbfc3a8, 0xb7c4b8, new Vector3(14f, 152f, 0f), 0xe9dfbf, 0.58f,
            0x728a82, 0x4e6558, 0x222e29, 0x6a857a, 0.0040f, 0.68f),
        R("霜脊群山", "RIMEFANG PEAKS", "雪线压在铁灰色的山脊上，云层低得几乎碰到松梢。", 0xc2d0d6,
            0x25557e, 0x7ba7c8, 0xe3e9e6, 0xf5f6f4, new Vector3(19f, -28f, 0f), 0xfff4dc, 1.00f,
            0x97adbc, 0x7c8e9d, 0x40505c, 0xacbcc4, 0.0030f, 0.48f),
        R("风蚀高地", "WINDSCAR MOOR", "风把野草压成一片起伏的浪。这里什么也没有，只有路。", 0xc4b178,
            0x2d5e89, 0x88b3c8, 0xf0d8a5, 0xfaf0dc, new Vector3(21f, -41f, 0f), 0xffe2a6, 1.02f,
            0x93a29a, 0x7b7762, 0x343126, 0xa3b0a0, 0.0021f, 0.47f),
        R("余烬山原", "ASHFALL REACH", "群山仍在呼吸。烬风卷过焦土，熔岩在远脊下翻涌。", 0xc3a08c,
            0x353b4f, 0x8e7780, 0xdaa588, 0xc6aba5, new Vector3(13f, -128f, 0f), 0xffb877, 0.78f,
            0xa49795, 0x806964, 0x423136, 0x887a7d, 0.0027f, 0.56f),
    };

    public static string Name(int id)
    {
        if (id >= 0 && id < Realms.Length) return Realms[id].name;
        return "无垠海";
    }
}
