using UnityEngine;

/// <summary>Art direction for the twelve reaches of Wyrdlands.</summary>
[System.Serializable]
public class WyrdBiome
{
    public string name;
    public string english;
    public string terrain;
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
    public float fov;
}

public static class WyrdCatalog
{
    public static Color Hex(int rgb)
    {
        return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
    }

    static WyrdBiome B(string name, string english, string terrain, string motto, int accent,
        int skyTop, int skyMid, int skyBottom, int cloudColor, Vector3 sunEuler, int sunColor, float sunIntensity,
        int ambientSky, int ambientEquator, int ambientGround, int fogColor, float fogDensity, float cloudAmount, float fov)
    {
        return new WyrdBiome
        {
            name = name, english = english, terrain = terrain, motto = motto, accent = Hex(accent),
            skyTop = Hex(skyTop), skyMid = Hex(skyMid), skyBottom = Hex(skyBottom), cloudColor = Hex(cloudColor),
            sunEuler = sunEuler, sunColor = Hex(sunColor), sunIntensity = sunIntensity,
            ambientSky = Hex(ambientSky), ambientEquator = Hex(ambientEquator), ambientGround = Hex(ambientGround),
            fogColor = Hex(fogColor), fogDensity = fogDensity, cloudAmount = cloudAmount, fov = fov
        };
    }

    public static readonly WyrdBiome[] Biomes =
    {
        B("翡翠丘原", "JADEVEIL DOWNS", "ROLLING MEADOW", "风从草尖醒来，花野一路铺到天边。", 0x9be7a8,
            0x3286cf, 0x8ed3f6, 0xf1e6bd, 0xfff3db, new Vector3(43, -38, 0), 0xfff0cf, 0.94f,
            0x829dbb, 0x687c64, 0x2a3d32, 0xb2ced3, 0.0034f, 0.48f, 53f),
        B("金叶古林", "AURELIAN GOLDWOOD", "GILDED OLD-GROWTH", "每一片叶，都收藏着不肯落下的夕阳。", 0xffd166,
            0x3283c2, 0xf7d18b, 0xed9e47, 0xffe9bf, new Vector3(27, -58, 0), 0xffcb74, 0.92f,
            0x8c9eaf, 0x7e6d4c, 0x332b20, 0xd9b681, 0.0042f, 0.38f, 53f),
        B("绯樱溪谷", "SAKURANE VALE", "BLOSSOM VALLEY", "山溪转过弯，春天便落满了肩头。", 0xffa6c9,
            0x558dde, 0xffcfe5, 0xffb3d2, 0xfff2fa, new Vector3(30, 32, 0), 0xffdce8, 0.92f,
            0xa7b6dc, 0x9f8196, 0x3b3344, 0xf2c4d6, 0.0038f, 0.42f, 53f),
        B("流金沙海", "SUNSCAR ERG", "WIND-SCULPTED DUNES", "沙丘把风的形状，刻成无边金色海浪。", 0xffbf69,
            0x2588cf, 0xa5d9ea, 0xffc978, 0xffedc8, new Vector3(54, -38, 0), 0xffe3ae, 0.88f,
            0x8eabc4, 0x97784e, 0x4b3021, 0xd9ad6e, 0.0036f, 0.25f, 53f),
        B("碧潮群岛", "TIDEGLASS ATOLLS", "CORAL LAGOON", "珊瑚色的浅滩，把海光碎成千万枚琉璃。", 0x4fe0d0,
            0x108fd4, 0x78dbf2, 0xd1fff1, 0xffffff, new Vector3(58, -70, 0), 0xfff4d6, 0.96f,
            0x8fc6df, 0x5b9a97, 0x204244, 0x93d2cc, 0.0027f, 0.50f, 55f),
        B("雾苔幽泽", "GLOAMFEN MIRE", "MISTBOUND FEN", "雾在苔藓上漫步，古树把根须伸进梦中。", 0x6dd6bd,
            0x183845, 0x487775, 0x8ba896, 0x8ec9b8, new Vector3(30, 162, 0), 0xc9ecdf, 1.0f,
            0x7eabae, 0x54776b, 0x263a35, 0x4c7b74, 0.0092f, 0.62f, 52f),
        B("霜牙雪峰", "FROSTFANG PEAKS", "ALPINE SNOW RANGE", "群山披上霜白的铠甲，静听雪落无声。", 0xb8e3ff,
            0x2367ae, 0x73b0e3, 0xd9edff, 0xf4f8ff, new Vector3(36, -28, 0), 0xe9f3ff, 1.06f,
            0x8aa6c3, 0x7f94ab, 0x3f4d61, 0xb0c8df, 0.0046f, 0.34f, 54f),
        B("星屑晶原", "PRISMERE STEPPE", "RESONANT CRYSTAL FIELD", "大地裂开彩色星河，晶体折射出极光。", 0xd59bff,
            0x1c194c, 0x5d42a3, 0xb866b7, 0xe6b8ef, new Vector3(34, 140, 0), 0xffe2fa, 0.98f,
            0x7468b8, 0x62528c, 0x2b2247, 0x8f7bc0, 0.0052f, 0.30f, 53f),
        B("月菇幽谷", "MYCELIA HOLLOW", "BIOLUMINESCENT GROVE", "蓝紫色的夜里，巨大菌伞一盏盏亮起。", 0x59f1e4,
            0x09142f, 0x262f6e, 0x5658a4, 0x7d8bda, new Vector3(22, 150, 0), 0xa4c8ff, 0.84f,
            0x6d8edb, 0x385185, 0x17213f, 0x263b70, 0.0064f, 0.22f, 54f),
        B("烬心火山", "CINDERSOUL CALDERA", "LIVING BASALT CALDERA", "黑曜岩之间，大地仍滚烫地呼吸。", 0xff8a4c,
            0x161321, 0x632b2c, 0xf0773f, 0x4a2d33, new Vector3(18, 140, 0), 0xffa45e, 1.28f,
            0xff9a72, 0x70423b, 0x291818, 0x77372d, 0.0058f, 0.48f, 54f),
        B("赤岩荒原", "VERMILION BADLANDS", "STRATIFIED CANYONLANDS", "风削出千层赤壁，岩层写满远古的火。", 0xff9573,
            0x326eae, 0xe0a67f, 0xf39558, 0xffd0ae, new Vector3(38, -30, 0), 0xffd2a2, 0.92f,
            0x9a9bb8, 0x936a59, 0x4c271f, 0xd09973, 0.0044f, 0.28f, 53f),
        B("苍杉古境", "ELDERWOOD RISE", "ANCIENT MIST FOREST", "千年云杉遮天，石塔与青苔守护旧日回声。", 0x8fd3a3,
            0x173f52, 0x548996, 0xc1d8c2, 0xc8e1d4, new Vector3(28, 38, 0), 0xd6eed7, 1.08f,
            0x94bfc0, 0x60847e, 0x263e3a, 0x8eb4ad, 0.0055f, 0.42f, 53f),
    };

    public const string WorldName = "WYRDLANDS";
    public const string WorldSubtitle = "十二异境 · 世界生态原型";
}
