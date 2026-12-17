namespace Plumgen.GameFiles.MbinCompiler;

// the worker checks the type and guid against known biome layouts before decoding. a compiler stamp alone cannot
// select executable code.
internal sealed record LegacyLibrary(string Version, string Hash, int Size, ulong Objects, ulong Biome = 0, ulong List = 0, bool UsesExml = false, ushort Format = 3300)
{
    internal bool NamedHeader => Format != 3300;

    private static readonly LegacyLibrary[] Known =
    [
        new("v6.45.0-pre1", "f93fdf57382ca56d3d15a3e607226432f8d94a899971e2eeb95d918e096910d2", 1772544, 0xD9EF32E0FD385B51),
        new("v6.17.0-pre3", "0c3bde6dc529bdf98573a4418eb841365c836dbfdd2eb9f657d7457cb3ea8d49", 1684992,
            0xE52438DBBF69ABD0, 0x54CE447B1FB78A07, 0x92E0CEE9F54BB93B),
        new("v5.74.0-pre3", "3a01ad55a2e70c845885858980c713923f38f9b822a678e9c0f4f3d9dcb28147", 1651712,
            0xE264E9CF58569C75, 0x54CE447B1FB78A07, 0x92E0CEE9F54BB93B),
        // worlds part 1. the object layout changed twice while the biome and list layouts stayed the same.
        new("v5.29.0-pre1", "ed7ccdfba3e54fc6aa66acc1e57962a7be61c27bbb95c2df9845c6e6e4dd8f58", 1564672,
            0x6C6BE161CED482FE, 0x3CE0F372B4EC0F32, 0x2DC849CF51AD2756, UsesExml: true),
        new("v5.12.0-pre1", "6674bc8d8d1b2d531fd7fe362ec09e00c2c2ebae8fb23d1714871dc3800caab0", 1553920,
            0xA0852E5D7B7DEA84, 0x3CE0F372B4EC0F32, 0x2DC849CF51AD2756, UsesExml: true),
        new("v5.04.0-pre1", "fc9b252e17921107668156ea620923ea9f8d2b01142566ac7796dfb632395b86", 1540096,
            0x957522356CFED454, 0x3CE0F372B4EC0F32, 0x2DC849CF51AD2756, UsesExml: true),
        // named headers need only one reader per distinct set of biome layouts.
        new("v4.73.0-pre1", "3aaeb7e05b98276ca91b808cb150b5944586e9bb97a08b3fe13e2ef0739f6e61", 1449984,
            0x616E48F2037DCC39, 0x616EDA013CF933EB, 0x4EF84F8DD6C19D05, UsesExml: true, Format: 3250),
        new("v4.47.0-pre1", "f0810834b24d1f63d8abece32c05f093884b7e3a70ece31894c6a4b2e397ba78", 1176064,
            0x3892104CE6740A52, 0x01CBE36B08EA2C89, 0x511D4AE63F5A1166, UsesExml: true, Format: 2500),
        new("v4.37.0-pre1", "fb060dbd16169912932e42f03e362b8ea1a30604fa7251eb81e629c0b1931136", 1157120,
            0xDA876B3EF16F7072, 0x01CBE36B08EA2C89, 0x511D4AE63F5A1166, UsesExml: true, Format: 2500),
        new("v4.25.0-pre1", "d8f16347849b10aa821f5532aedad89e61af0433b8603089b159bc1ec5aefa98", 1153536,
            0x1A3BB17F4177E941, 0x01CBE36B08EA2C89, 0x05233F130695BC50, UsesExml: true, Format: 2500),
        new("v4.08.0-pre1", "2eaf1fa1f26123f5f463c8b164ebe01f47cf2cdc123c150ddadd00b320fd3ade", 1115136,
            0x418D1096808711A4, 0x528D16C1FB645749, 0xF545F6DE48D0C615, UsesExml: true, Format: 2500),
        new("v3.99.1-pre1", "23f963d545e22f90613387b901687ca84fe4ed141a587a43bfbc6813be6856c7", 1191424,
            0xA1D8D48558421765, 0x5EA924B84E8AD457, 0xE7B20F162CA4FB38, UsesExml: true, Format: 2500),
        new("v3.82.0-pre2", "afa998a2ed603bc07d9a3942b562db30949a0385a17873bedceba741087c2cf4", 1140224,
            0x20AF9A9046D99DEB, 0x5EA924B84E8AD457, 0xE7B20F162CA4FB38, UsesExml: true, Format: 2500),
        new("v3.52.0-pre2", "f9dc36bace3a30e39887ae5f1782d1e8b60bcb483c0765a4e2bf1aa8250b12fe", 1050624,
            0xD7CB6A6690A51D88, 0xE1057DFD12CBAF47, 0xCA4117113AA28365, UsesExml: true, Format: 2500),
        new("v3.34.0-pre2", "86a3da319d44212fdba36f0415a84c7221e9a9dcadd4c1a5b71608560a8f7d1f", 1048064,
            0x36211380856E60F3, 0xE1057DFD12CBAF47, 0xCA4117113AA28365, UsesExml: true, Format: 2500),
        new("v3.10.0-pre1", "513b3d8f67e2478deca9560033f714f9d490ee1dddd2105a61e09275073cb8bc", 1007616,
            0x242E45032E698083, 0xE1057DFD12CBAF47, 0x4E450B0E08ABE9F0, UsesExml: true, Format: 2500),
        new("v2.61.1-pre2", "29a61107ebdd0db28c57987c515cdefdb6c8f0cb4fc52424de7db0302f7bb31a", 961024,
            0x25E28CE29A3A1F76, 0xA1D582A62484A3DE, 0xE0A38ABCE241BEF8, UsesExml: true, Format: 2500),
        new("v2.43.0-pre3", "58bd29b32a19c84f0a51f4e01836e4f602034d508d955c829a5d694fdef6573a", 919552,
            0xC6F50AA19CA19F24, 0x0D1AC608AD561BB6, 0xE0A38ABCE241BEF8, UsesExml: true, Format: 2500),
        new("v2.24.0-pre2", "4559fcd426aaf72201a8963786fa3d9c29ca8e2da459cbda4f2cfcf4d38932e7", 877568,
            0xFFDBA5695E1B2E3C, 0x26BD4F194341EF64, 0xE0A38ABCE241BEF8, UsesExml: true, Format: 2500),
        new("v1.78.0-pre1", "60b27887cc3b59a46674d496b6a64ca31ae6307148e3aa47363e7e29ea987603", 557056,
            0x89EA24456BA01812, 0xF0E5EFEAA98B886C, 0x73D64DB7C6194A4A, UsesExml: true, Format: 2500),
        new("v1.71.0-pre1", "7f0743760f1bc892673ae0290fa7c2415fa3c547a10ff151a6b8055ccfd6596d", 541184,
            0x40C095D3E7698705, 0xA6DB59482483CC14, 0xBC7CE3158055993D, UsesExml: true, Format: 2500)
    ];

    internal static LegacyLibrary? ByVersion(string version) => Known.FirstOrDefault(item => item.Version == version);
    internal static LegacyLibrary? Match(MbinSignature signature) => Known.Where(item =>
        signature.Format == item.Format && signature.Guid != 0 && signature.Guid == (signature.NameHash switch
        {
            0xA5E5246F => item.Objects,
            0x79FEF5EB => item.Biome,
            0xD7B3E587 => item.List,
            _ => 0UL
        }))
        .OrderByDescending(item => item.Version == signature.Stamp).FirstOrDefault();
}
