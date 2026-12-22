// NoVRC 부팅 애니메이션 장면 (NowKit/Boot/gen_boot.py 가 만든 파일. 고치려면 거기서)
internal static class BootScene
{
    public static readonly int Light = 0xFF6B6B, Dark = 0xC9243A, Ms = 980;
    public static readonly string[] Parts =
    {
        "S|M36,44h36c3.5,0 6,2.5 6,6v11c0,3.5 -2.5,6 -6,6h-11l-4.5,-5.5h-5l-4.5,5.5h-11c-3.5,0 -6,-2.5 -6,-6v-11c0,-3.5 2.5,-6 6,-6z|s 60 340 0.4 1 b;a 60 200 0 1;sh 640 900 9",
        "S|M33,33L75,75|a 440 470 0 1;tr 440 640 0 1 i;sh 640 900 9",
        "W|640",
    };
}
