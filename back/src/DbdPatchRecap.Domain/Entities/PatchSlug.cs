using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Versions;

namespace DbdPatchRecap.Domain.Entities;

public static class PatchSlug
{
    public static string For(GameVersion version, Channel channel) =>
        channel == Channel.Ptb ? $"{version}-ptb" : version.ToString();
}
