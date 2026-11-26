namespace NEXUS.windowsforms;

using System.Runtime.InteropServices;

/// <summary>Background music and separately adjustable generated game sounds.</summary>
internal static class GameAudio
{
    private static readonly object Sync = new();
    private static object? musicPlayer;
    private static readonly Dictionary<(string Path, int Volume), string> volumeAdjustedWaves = new();
    private static string? shotEffectPath;
    private static string? damageEffectPath;
    private static string? smallMonsterEffectPath;
    private static string? largeMonsterEffectPath;
    private static string? coinEffectPath;
    private static string? starEffectPath;
    private static int masterVolume = 80;
    private static int musicVolume = 70;
    private static int coinVolume = 90;
    private static int weaponVolume = 90;
    private static int monsterVolume = 100;
    private static bool musicEnabled = true;
    private const uint PlaySoundAsync = 0x0001;
    private const uint PlaySoundNoDefault = 0x0002;
    private const uint PlaySoundFile = 0x00020000;

    [DllImport("winmm.dll", EntryPoint = "PlaySoundW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlayWaveFile(string fileName, IntPtr module, uint flags);

    public static int MasterVolume => masterVolume;
    public static int MusicVolume => musicVolume;
    public static int CoinVolume => coinVolume;
    public static int WeaponVolume => weaponVolume;
    public static int MonsterVolume => monsterVolume;
    public static bool MusicEnabled => musicEnabled;

    public static void SetMusicEnabled(bool enabled)
    {
        lock (Sync)
        {
            musicEnabled = enabled;
            try
            {
                if (musicPlayer is not null)
                {
                    dynamic player = musicPlayer;
                    player.settings.volume = EffectiveMusicVolume();
                }
            }
            catch
            {
                // Keep the rest of the game audio available if the media component is unavailable.
            }
        }
    }

    public static void Start()
    {
        lock (Sync)
        {
            if (musicPlayer is not null) return;
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", "nexus-ambient.m4a");
            if (!File.Exists(path)) return;

            try
            {
                musicPlayer = CreatePlayer();
                dynamic player = musicPlayer;
                player.URL = path;
                player.settings.setMode("loop", true);
                player.settings.volume = EffectiveMusicVolume();
                player.controls.play();
            }
            catch
            {
                Release(ref musicPlayer);
            }
        }
    }

    public static void SetVolumes(int master, int music, int coins, int weapon, int monsters)
    {
        lock (Sync)
        {
            masterVolume = Math.Clamp(master, 0, 100);
            musicVolume = Math.Clamp(music, 0, 100);
            coinVolume = Math.Clamp(coins, 0, 100);
            weaponVolume = Math.Clamp(weapon, 0, 100);
            monsterVolume = Math.Clamp(monsters, 0, 100);
            try
            {
                if (musicPlayer is not null)
                {
                    dynamic player = musicPlayer;
                    player.settings.volume = EffectiveMusicVolume();
                }
            }
            catch
            {
                // Keep the game usable if the system media component is unavailable.
            }
        }
    }

    public static void PlayWeaponShot() => PlayEffect(GetShotEffect(), EffectiveWeaponVolume());
    public static void PlayDamage() => PlayEffect(GetDamageEffect(), BoostMonsterVolume(1.35F));
    public static void PlayCoinPickup() => PlayEffect(GetCoinEffect(), EffectiveCoinVolume());
    public static void PlayStarReward() => PlayEffect(GetStarEffect(), EffectiveMonsterVolume());
    public static void PlayMonsterNotice(bool isLarge, float proximity)
    {
        var path = isLarge ? GetLargeMonsterEffect() : GetSmallMonsterEffect();
        var distanceScale = 0.86F + 0.14F * Math.Clamp(proximity, 0, 1);
        PlayCreatureEffect(path, (int)(BoostMonsterVolume(1.35F) * distanceScale));
    }

    public static void Stop()
    {
        lock (Sync)
        {
            Release(ref musicPlayer);
        }
    }

    private static void PlayEffect(string path, int volume) => PlayWave(path, volume);

    private static void PlayCreatureEffect(string path, int volume)
        => PlayWave(path, volume);

    private static void PlayWave(string path, int volume)
    {
        if (volume <= 0 || !File.Exists(path)) return;
        lock (Sync)
        {
            try
            {
                var adjustedPath = GetVolumeAdjustedWave(path, Math.Clamp(volume, 0, 100));
                PlayWaveFile(adjustedPath, IntPtr.Zero, PlaySoundFile | PlaySoundAsync | PlaySoundNoDefault);
            }
            catch
            {
                // Audio failures must not interrupt gameplay.
            }
        }
    }

    private static string GetVolumeAdjustedWave(string sourcePath, int volume)
    {
        var key = (sourcePath, volume);
        if (volumeAdjustedWaves.TryGetValue(key, out var cachedPath) && File.Exists(cachedPath)) return cachedPath;

        var source = File.ReadAllBytes(sourcePath);
        if (source.Length < 44) return sourcePath;
        var adjusted = sourcePath[..^4] + $"-v{volume}.wav";
        if (!File.Exists(adjusted))
        {
            for (var offset = 44; offset + 1 < source.Length; offset += 2)
            {
                var sample = BitConverter.ToInt16(source, offset);
                var scaled = (short)Math.Clamp((int)(sample * (volume / 100F)), short.MinValue, short.MaxValue);
                BitConverter.TryWriteBytes(source.AsSpan(offset, sizeof(short)), scaled);
            }
            File.WriteAllBytes(adjusted, source);
        }
        volumeAdjustedWaves[key] = adjusted;
        return adjusted;
    }

    private static object CreatePlayer()
    {
        var playerType = Type.GetTypeFromProgID("WMPlayer.OCX");
        if (playerType is null)
            throw new InvalidOperationException("Windows Media Player is unavailable.");
        dynamic player = Activator.CreateInstance(playerType)
            ?? throw new InvalidOperationException("Windows Media Player could not be created.");
        player.uiMode = "none";
        player.enableContextMenu = false;
        player.settings.autoStart = false;
        return (object)player;
    }

    private static void Release(ref object? playerObject)
    {
        if (playerObject is null) return;
        try
        {
            dynamic player = playerObject;
            player.controls.stop();
            player.close();
        }
        catch { }
        try
        {
            if (Marshal.IsComObject(playerObject)) Marshal.FinalReleaseComObject(playerObject);
        }
        catch { }
        playerObject = null;
    }

    private static int EffectiveMusicVolume() => musicEnabled ? (masterVolume * musicVolume + 50) / 100 : 0;
    private static int EffectiveCoinVolume() => (masterVolume * coinVolume + 50) / 100;
    private static int EffectiveWeaponVolume() => (masterVolume * weaponVolume + 50) / 100;
    private static int EffectiveMonsterVolume() => (masterVolume * monsterVolume + 50) / 100;
    private static int BoostMonsterVolume(float boost) => Math.Clamp((int)(EffectiveMonsterVolume() * boost), 0, 100);

    private static string GetShotEffect() => shotEffectPath ??= CreateWeaponSound();
    private static string GetDamageEffect() => damageEffectPath ??= CreateTone("nexus-damage.wav", 240, 95, 230);
    private static string GetSmallMonsterEffect() => smallMonsterEffectPath ??= CreateMonsterSound("nexus-monster-small.wav", false);
    private static string GetLargeMonsterEffect() => largeMonsterEffectPath ??= CreateMonsterSound("nexus-monster-large.wav", true);
    private static string GetCoinEffect() => coinEffectPath ??= CreateChime("nexus-coin-pickup.wav", false);
    private static string GetStarEffect() => starEffectPath ??= CreateChime("nexus-star-reward.wav", true);

    private static string CreateWeaponSound()
    {
        const int sampleRate = 22050;
        const float duration = 0.28F;
        var count = (int)(sampleRate * duration);
        var samples = new short[count];
        var random = new Random(9281);
        var phase = 0F;
        var lowPhase = 0F;
        for (var i = 0; i < count; i++)
        {
            var t = i / (float)sampleRate;
            var progress = t / duration;
            var frequency = 1120 * MathF.Pow(195F / 1120F, progress);
            phase += 2 * MathF.PI * frequency / sampleRate;
            lowPhase += 2 * MathF.PI * (118 - 48 * progress) / sampleRate;
            var attack = MathF.Min(1, t / 0.004F);
            var tail = MathF.Exp(-progress * 5.2F);
            var noise = (random.NextSingle() * 2 - 1) * MathF.Exp(-t * 52F);
            var crack = (random.NextSingle() * 2 - 1) * MathF.Exp(-t * 135F);
            var energy = (MathF.Sin(phase) * 0.56F + MathF.Sin(phase * 2.03F) * 0.18F) * attack * tail;
            var body = MathF.Sin(lowPhase) * 0.34F * tail;
            samples[i] = ToPcm(energy + body + noise * 0.24F + crack * 0.22F);
        }
        return WriteWave("nexus-shot-enhanced.wav", samples, sampleRate);
    }

    private static string CreateMonsterSound(string fileName, bool isLarge)
    {
        const int sampleRate = 22050;
        var duration = isLarge ? 0.72F : 0.48F;
        var count = (int)(sampleRate * duration);
        var samples = new short[count];
        var random = new Random(isLarge ? 7719 : 4361);
        var phase = 0F;
        var subPhase = 0F;
        var startFrequency = isLarge ? 245F : 460F;
        var endFrequency = isLarge ? 82F : 145F;

        for (var i = 0; i < count; i++)
        {
            var t = i / (float)sampleRate;
            var progress = t / duration;
            var vibrato = MathF.Sin(t * (isLarge ? 23F : 31F)) * (isLarge ? 7F : 16F);
            var frequency = startFrequency + (endFrequency - startFrequency) * progress + vibrato;
            phase += 2 * MathF.PI * Math.Max(35, frequency) / sampleRate;
            subPhase += 2 * MathF.PI * Math.Max(25, frequency * 0.51F) / sampleRate;
            var attack = MathF.Min(1, t / (isLarge ? 0.055F : 0.025F));
            var envelope = attack * MathF.Pow(1 - progress, isLarge ? 0.78F : 1.1F);
            var texture = (random.NextSingle() * 2 - 1) * (isLarge ? 0.13F : 0.09F) * envelope;
            var growl = (MathF.Sin(phase) * 0.48F + MathF.Sin(phase * 2.1F) * 0.22F + MathF.Sin(subPhase) * 0.3F) * envelope;
            samples[i] = ToPcm(growl + texture);
        }
        return WriteWave(fileName, samples, sampleRate);
    }

    private static string CreateChime(string fileName, bool starReward)
    {
        const int sampleRate = 22050;
        const float duration = 0.52F;
        var count = (int)(sampleRate * duration);
        var samples = new short[count];
        var notes = starReward ? new[] { 740F, 988F, 1480F } : new[] { 1760F, 1397F, 1047F };
        var starts = starReward ? new[] { 0F, 0.12F, 0.25F } : new[] { 0F, 0.105F, 0.21F };
        for (var i = 0; i < count; i++)
        {
            var t = i / (float)sampleRate;
            var chime = 0F;
            for (var note = 0; note < notes.Length; note++)
            {
                var local = t - starts[note];
                if (local < 0) continue;
                var envelope = MathF.Exp(-local * (starReward ? 7.8F : 10.5F));
                var fundamental = MathF.Sin(2 * MathF.PI * notes[note] * local);
                var overtone = MathF.Sin(2 * MathF.PI * notes[note] * 2.76F * local) * 0.32F;
                chime += (fundamental + overtone) * envelope * (note == 0 ? 0.25F : 0.21F);
            }
            samples[i] = ToPcm(chime);
        }
        return WriteWave(fileName, samples, sampleRate);
    }

    private static short ToPcm(float sample) => (short)(Math.Clamp(sample, -0.96F, 0.96F) * short.MaxValue);

    private static string WriteWave(string name, short[] samples, int sampleRate)
    {
        var path = Path.Combine(Path.GetTempPath(), name);
        if (File.Exists(path)) return path;
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);
        var dataBytes = samples.Length * sizeof(short);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + dataBytes);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(sampleRate);
        writer.Write(sampleRate * sizeof(short));
        writer.Write((short)sizeof(short));
        writer.Write((short)16);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
        writer.Write(dataBytes);
        foreach (var sample in samples) writer.Write(sample);
        return path;
    }

    private static string CreateTone(string name, float startFrequency, float endFrequency, int durationMs)
    {
        var path = Path.Combine(Path.GetTempPath(), name);
        if (File.Exists(path)) return path;

        const int sampleRate = 22050;
        var sampleCount = sampleRate * durationMs / 1000;
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);
        var dataBytes = sampleCount * sizeof(short);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + dataBytes);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(sampleRate);
        writer.Write(sampleRate * sizeof(short));
        writer.Write((short)sizeof(short));
        writer.Write((short)16);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
        writer.Write(dataBytes);

        for (var i = 0; i < sampleCount; i++)
        {
            var progress = i / (float)sampleCount;
            var frequency = startFrequency + (endFrequency - startFrequency) * progress;
            var envelope = MathF.Min(1, i / (sampleRate * 0.012F)) * MathF.Pow(1 - progress, 1.7F);
            var sample = MathF.Sin(2 * MathF.PI * frequency * i / sampleRate) * envelope * 0.48F;
            writer.Write((short)(sample * short.MaxValue));
        }
        return path;
    }
}
