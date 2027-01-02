using System;
using System.Buffers;
using System.Buffers.Text;
using System.Collections.Generic;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace ChopChopMeow;

/// <summary>Names one entry of a world update by its kind and id, or one entry shared by all players.</summary>
public readonly record struct EntryKey(byte Prefix, int Id) {
    public const byte Thing = (byte)'t', Worker = (byte)'w', Wolf = (byte)'f', Order = (byte)'o', Player = (byte)'p', State = (byte)'s', Work = (byte)'k', Paths = (byte)'g', Pipes = (byte)'u', PipeWater = (byte)'v', PipeJam = (byte)'j', Sand = (byte)'b', CampfireMusic = (byte)'m', Clock = (byte)'c', Backpack = (byte)'i', Ferry = (byte)'r';
    public const byte Deer = (byte)'d', DeerHoofprints = (byte)'e';
    public const byte FishNets = (byte)'y';
    /// <summary>A committed surface crossing, keyed by player ID or the negative of a worker ID.</summary>
    public const byte Crossings = (byte)'x';
    public const byte RatBurrow = (byte)'q';
    public const byte FishSchoolRelocations = (byte)'h';
    public const byte Boar = (byte)'a';
    public const byte Temperature = (byte)'z';
    public const byte LogSplits = (byte)'n';
    public const byte Owl = (byte)'l';
    public const byte LakeIce = (byte)'L';
    public const byte Surveys = (byte)'S';
    public const byte Geologist = (byte)'G';
    public const byte PipeRepairs = (byte)'R';
    public const byte StruckAnimals = (byte)'T';
    /// <summary>A changed entry that carries only its changed fields is named with this in front.</summary>
    public const byte Patched = (byte)'~';
    /// <summary>Longest name: a patch mark, a prefix, a colon and an int.</summary>
    public const int MaxName = 14;

    /// <summary>Writes the name, such as "t:12", and returns its length.</summary>
    public int Format(Span<byte> name, bool patched) {
        int at = 0;
        if (patched) name[at++] = Patched;
        name[at++] = Prefix; name[at++] = (byte)':';
        Utf8Formatter.TryFormat(Id, name[at..], out int written);
        return at + written;
    }

    public static bool TryParse(ReadOnlySpan<byte> name, out EntryKey key, out bool patched) {
        patched = name.Length > 0 && name[0] == Patched;
        if (patched) name = name[1..];
        key = default;
        if (name.Length < 3 || name[1] != (byte)':' || !Utf8Parser.TryParse(name[2..], out int id, out int used) || used != name.Length - 2) return false;
        key = new EntryKey(name[0], id);
        return true;
    }
}

/// <summary>The world as entries of compact JSON that can be compared one by one. Arrays are never changed once made, so snapshots share the unchanged ones.</summary>
public sealed class Snapshot : Dictionary<EntryKey, byte[]> {
    /// <summary>Whether two entries hold the same bytes, shared arrays first.</summary>
    public static bool Same(byte[] a, ReadOnlySpan<byte> b) => a.AsSpan() == b || a.AsSpan().SequenceEqual(b);
}

/// <summary>
/// Turns the world into snapshots and the difference between two snapshots into a compressed update, and back.
/// It reuses its buffers and snapshot tables, and an entry that has not changed since the last snapshot keeps its array, so only what changed allocates.
/// </summary>
public sealed class WorldUpdates {
    private static readonly JsonSerializerOptions Compact = new(GameData.Json) { WriteIndented = false };
    // Entries shared separately from the state, the fog each machine works out, the wolves inside the dens, which no window shows, and the server's saltpeter site history.
    // The clock has a small entry of its own: a guest copies a changed entry whole, and the clock changes on every update.
    public static readonly HashSet<string> OutsideStateEntry = new[] { nameof(SaveState.Time), nameof(SaveState.PlaySeconds), nameof(SaveState.Things), nameof(SaveState.Workers), nameof(SaveState.Wolves), nameof(SaveState.DenWolves), nameof(SaveState.ValleyDeer), nameof(SaveState.DeerHoofprints), nameof(SaveState.Boars), nameof(SaveState.StruckAnimals), nameof(SaveState.RatBurrows), nameof(SaveState.Owls), nameof(SaveState.Orders), nameof(SaveState.Ferries), nameof(SaveState.FishNets), nameof(SaveState.Explored), nameof(SaveState.BadlandsExplored), nameof(SaveState.Remembered), nameof(SaveState.Party), nameof(SaveState.Owner), nameof(SaveState.GravelPaths), nameof(SaveState.StrippedSand), nameof(SaveState.SteelPipes), nameof(SaveState.PipeWater), nameof(SaveState.PipeJam), nameof(SaveState.PipeRepairs), nameof(SaveState.FishSchoolRelocations), nameof(SaveState.UsedSaltpeterSites), nameof(SaveState.GeologicalSurveyOrders), nameof(SaveState.LakeIceHoles), nameof(SaveState.GeologistVisit), nameof(SaveState.RefreezingIce), nameof(SaveState.IceCracks) }.ToHashSet();
    // Other shared fields travel together in the state entry.
    private static readonly JsonSerializerOptions Rest = new(Compact) {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver {
            Modifiers = {
                info => {
                    if (info.Type != typeof(SaveState)) return;
                    foreach (var p in info.Properties.Where(p => OutsideStateEntry.Contains(p.Name)).ToList()) info.Properties.Remove(p);
                    // A whole fog map for every update's state would be wasted: a state entry does not carry one.
                    info.CreateObject = static () => new SaveState([]);
                }
            }
        }
    };
    private static readonly JsonTypeInfo<SaveState> StateInfo = (JsonTypeInfo<SaveState>)Rest.GetTypeInfo(typeof(SaveState));

    private readonly Stack<Snapshot> spare = new();
    private readonly ArrayBufferWriter<byte> entry = new(4096), update = new(1 << 16), merged = new(4096);
    private readonly Utf8JsonWriter entryWriter, updateWriter, mergedWriter;
    private byte[] packed = new byte[1 << 16], unpacked = new byte[1 << 16];
    /// <summary>Largest decompressed message a guest accepts.</summary>
    private const int MaxUpdate = 1 << 28;
    private readonly List<Range> nowFields = new(), thenFields = new(), patchFields = new();
    // The snapshot taken last, whose arrays the next one keeps where nothing changed.
    private Snapshot? last;

    public WorldUpdates() {
        var options = new JsonWriterOptions { SkipValidation = true };
        entryWriter = new Utf8JsonWriter(entry, options); updateWriter = new Utf8JsonWriter(update, options); mergedWriter = new Utf8JsonWriter(merged, options);
    }

    /// <summary>A snapshot no update needs any more goes back to be reused.</summary>
    public void Release(Snapshot snapshot) {
        if (snapshot == last) last = null;
        snapshot.Clear();
        spare.Push(snapshot);
    }

    public Snapshot Empty() => spare.Count > 0 ? spare.Pop() : new Snapshot();

    /// <summary>The world as entries: each thing, worker, wolf, trade order, ferry, player and player's backpack under its id, the clock, the rest of the world, what each worker is doing, the gravel paths, stripped sand, steel pipes and packed crates.</summary>
    public Snapshot Capture(World world, bool paused = false) {
        var s = world.S;
        world.NumberWolvesAndOrders();
        world.ShareHeldStacks();
        var snapshot = Empty();
        Write(snapshot, new EntryKey(EntryKey.State, 0), s, StateInfo);
        entry.ResetWrittenCount(); entryWriter.Reset(entry);
        entryWriter.WriteStartObject();
        entryWriter.WriteNumber("Time"u8, s.Time);
        entryWriter.WriteNumber("PlaySeconds"u8, s.PlaySeconds);
        entryWriter.WriteEndObject();
        Keep(snapshot, new EntryKey(EntryKey.Clock, 0));
        entry.ResetWrittenCount(); entryWriter.Reset(entry);
        entryWriter.WriteStartObject();
        Span<byte> name = stackalloc byte[EntryKey.MaxName];
        foreach (var w in s.Workers) {
            Utf8Formatter.TryFormat(w.Id, name, out int length);
            entryWriter.WriteNumber(name[..length], w.WorkUpdate);
        }
        entryWriter.WriteEndObject();
        Keep(snapshot, new EntryKey(EntryKey.Work, 0));
        var playback = paused ? CampfirePlayback.Paused
            : world.Sleep.SpeedingUp ? CampfirePlayback.FastForwarding : CampfirePlayback.Normal;
        Write(snapshot, new EntryKey(EntryKey.CampfireMusic, 0), world.CampfireMusic.State with { Playback = playback },
            UpdateJson.Default.CampfireMusicState);
        // The state entry is written again on every update, as time moves: the tiles and crates, which seldom change, stay out of it.
        entry.ResetWrittenCount(); entryWriter.Reset(entry);
        entryWriter.WriteStartArray();
        foreach (int tile in s.GravelPaths) entryWriter.WriteNumberValue(tile);
        entryWriter.WriteEndArray();
        Keep(snapshot, new EntryKey(EntryKey.Paths, 0));
        Write(snapshot, new EntryKey(EntryKey.Sand, 0), s.StrippedSand, UpdateJson.Default.HashSetInt32);
        Write(snapshot, new EntryKey(EntryKey.FishSchoolRelocations, 0), s.FishSchoolRelocations, UpdateJson.Default.DictionaryInt32FishSchoolRelocation);
        Write(snapshot, new EntryKey(EntryKey.Surveys, 0), s.GeologicalSurveyOrders, UpdateJson.Default.ListGeologicalSurveyOrder);
        if (s.LogSplits.Count > 0) Write(snapshot, new EntryKey(EntryKey.LogSplits, 0), s.LogSplits, UpdateJson.Default.ListLogSplit);
        if (s.LakeIceHoles is { Count: > 0 } holes) Write(snapshot, new EntryKey(EntryKey.LakeIce, 0), holes, UpdateJson.Default.HashSetInt32);
        if (s.RefreezingIce is { Count: > 0 } ice) Write(snapshot, new EntryKey(EntryKey.LakeIce, 1), ice, UpdateJson.Default.DictionaryInt32Int32);
        if (s.IceCracks is { Count: > 0 } cracks) Write(snapshot, new EntryKey(EntryKey.LakeIce, 2), cracks, UpdateJson.Default.DictionaryInt32IceCrack);
        if (s.GeologistVisit != default) {
            Write(snapshot, new EntryKey(EntryKey.Geologist, 0), s.GeologistVisit, UpdateJson.Default.GeologistVisit);
            if (s.GeologistVisit.Geologist is Worker visitor && visitor.SurfaceCrossing.Crossing is SurfaceCrossing crossing)
                KeepCrossing(snapshot, new CrossingRange(crossing, visitor.SurfaceCrossing), -visitor.Id);
        }
        Write(snapshot, new EntryKey(EntryKey.Pipes, 0), s.SteelPipes, UpdateJson.Default.DictionaryInt32PipeTile);
        Write(snapshot, new EntryKey(EntryKey.PipeRepairs, 0), s.PipeRepairs, UpdateJson.Default.DictionaryInt32RepairWork);
        Write(snapshot, new EntryKey(EntryKey.PipeWater, 0), s.PipeWater, UpdateJson.Default.DictionaryInt32Double);
        Write(snapshot, new EntryKey(EntryKey.PipeJam, 0), s.PipeJam, UpdateJson.Default.DictionaryInt32Double);
        Write(snapshot, new EntryKey(EntryKey.FishNets, 0), s.FishNets, UpdateJson.Default.ListFishNet);
        foreach (var t in s.Things) Write(snapshot, new EntryKey(EntryKey.Thing, t.Id), t, UpdateJson.Default.Thing);
        foreach (var w in s.Workers) {
            Write(snapshot, new EntryKey(EntryKey.Worker, w.Id), w, UpdateJson.Default.Worker);
            if (w.SurfaceCrossing.Crossing is SurfaceCrossing crossing)
                KeepCrossing(snapshot, new CrossingRange(crossing, w.SurfaceCrossing), -w.Id);
        }
        foreach (var burrow in s.RatBurrows) Write(snapshot, new EntryKey(EntryKey.RatBurrow, burrow.Id), burrow, UpdateJson.Default.RatBurrow);
        foreach (var owl in s.Owls) Write(snapshot, new EntryKey(EntryKey.Owl, owl.Id), owl, UpdateJson.Default.Owl);
        foreach (var w in s.Wolves) Write(snapshot, new EntryKey(EntryKey.Wolf, w.Id), w, UpdateJson.Default.Wolf);
        foreach (var deer in s.ValleyDeer)
            Write(snapshot, new EntryKey(EntryKey.Deer, deer.Id), deer, UpdateJson.Default.ValleyDeer);
        foreach (var marks in s.DeerHoofprints)
            Write(snapshot, new EntryKey(EntryKey.DeerHoofprints, marks.Bush), marks, UpdateJson.Default.DeerHoofprints);
        if (s.Boars.Count > 0 && HasBadlandsPlayer(s))
            foreach (var boar in s.Boars) Write(snapshot, new EntryKey(EntryKey.Boar, boar.Id), boar, UpdateJson.Default.BadlandsBoar);
        foreach (var o in s.Orders) {
            // The crates on a cart only matter to the server, which leaves them in a box when the courier is killed.
            var cargo = o.Cargo;
            o.Cargo = null;
            try { Write(snapshot, new EntryKey(EntryKey.Order, o.Id), o, UpdateJson.Default.TradeOrder); } finally { o.Cargo = cargo; }
        }
        // A deer that runs from a tree changes on every update.
        if (s.StruckAnimals.Count > 0) Write(snapshot, new EntryKey(EntryKey.StruckAnimals, 0), s.StruckAnimals, UpdateJson.Default.ListStruckAnimal);
        foreach (var f in s.Ferries) Write(snapshot, new EntryKey(EntryKey.Ferry, f.Id), f, UpdateJson.Default.FerryState);
        foreach (var p in s.Players) {
            // Backpack and temperature have their own entries. Exposure clocks and saved oven links stay on the server.
            var backpack = p.Backpack;
            var temperature = p.TemperatureReading;
            var exposureClocks = (p.UninterruptedTemperatureExposure, p.TemperatureExposureAfterCollapse);
            var ovens = (p.LoadingCokeOvenId, p.RakingCokeOvenId);
            p.Backpack = null!;
            p.TemperatureReading = default;
            p.UninterruptedTemperatureExposure = p.TemperatureExposureAfterCollapse = 0;
            p.LoadingCokeOvenId = p.RakingCokeOvenId = 0;
            try { Write(snapshot, new EntryKey(EntryKey.Player, p.Id), p, UpdateJson.Default.PlayerState); } finally {
                p.Backpack = backpack;
                p.TemperatureReading = temperature;
                (p.UninterruptedTemperatureExposure, p.TemperatureExposureAfterCollapse) = exposureClocks;
                (p.LoadingCokeOvenId, p.RakingCokeOvenId) = ovens;
            }
            Write(snapshot, new EntryKey(EntryKey.Backpack, p.Id), backpack, UpdateJson.Default.Inventory);
            Write(snapshot, new EntryKey(EntryKey.Temperature, p.Id), temperature, UpdateJson.Default.PlayerTemperature);
            if (p.CaveFloor != null || p.BoatId != 0 || p.PierShed != 0 || p.Sheltered != 0 || p.SleepingAt != 0 ||
                p.Mauled || p.RespawnIn > 0 || p.TemperatureCollapsed || p.Door != Doorway.None) continue;
            if (p.SurfaceCrossing.Crossing is SurfaceCrossing crossing)
                KeepCrossing(snapshot, new CrossingRange(crossing, p.SurfaceCrossing), p.Id);
            else if (p.ReportedCrossingWarp == p.Warp)
                KeepCrossing(snapshot, p.ReportedCrossing, p.Id);
        }
        last = snapshot;
        return snapshot;
    }

    /// <summary>Boars keep moving on the host while everyone is elsewhere. The window only draws them from the Badlands surface.</summary>
    private static bool HasBadlandsPlayer(SaveState state) {
        foreach (var player in state.Players)
            if (player.CaveFloor == null && BadlandsTerrain.Contains(player.Pos)) return true;
        return false;
    }

    private void KeepCrossing(Snapshot snapshot, CrossingRange range, int actor) {
        if (range.Valid) Write(snapshot, new EntryKey(EntryKey.Crossings, actor), range, UpdateJson.Default.CrossingRange);
    }

    private void Write<T>(Snapshot snapshot, EntryKey key, T value, JsonTypeInfo<T> info) {
        entry.ResetWrittenCount(); entryWriter.Reset(entry);
        JsonSerializer.Serialize(entryWriter, value, info);
        Keep(snapshot, key);
    }

    /// <summary>Stores the entry just written, as the last snapshot's array when it holds the same bytes.</summary>
    private void Keep(Snapshot snapshot, EntryKey key) {
        entryWriter.Flush();
        var written = entry.WrittenSpan;
        snapshot[key] = last != null && last.TryGetValue(key, out var before) && Snapshot.Same(before, written) ? before : written.ToArray();
    }

    /// <summary>
    /// The entries of <paramref name="now"/> that differ from <paramref name="known"/>, all of them without it, with null for each entry that is gone, compressed.
    /// A changed entry only carries its changed fields, under its name with <see cref="EntryKey.Patched"/> in front.
    /// The span is valid until the next call.
    /// </summary>
    public ReadOnlySpan<byte> Delta(Snapshot now, Snapshot? known) {
        update.ResetWrittenCount(); updateWriter.Reset(update);
        updateWriter.WriteStartObject();
        Span<byte> name = stackalloc byte[EntryKey.MaxName];
        foreach (var (key, value) in now) {
            byte[]? before = null;
            if (known != null && known.TryGetValue(key, out before) && Snapshot.Same(before, value)) continue;
            if (before != null && WritePatch(key, value, before)) continue;
            updateWriter.WritePropertyName(name[..key.Format(name, false)]);
            updateWriter.WriteRawValue(value, skipInputValidation: true);
        }
        if (known != null)
            foreach (var key in known.Keys)
                if (!now.ContainsKey(key)) updateWriter.WriteNull(name[..key.Format(name, false)]);
        updateWriter.WriteEndObject();
        updateWriter.Flush();
        return Compress(update.WrittenSpan, ref packed);
    }

    /// <summary>Compresses into <paramref name="output"/>, growing it when needed, and returns the compressed part.</summary>
    private static ReadOnlySpan<byte> Compress(ReadOnlySpan<byte> json, ref byte[] output) {
        int room = BrotliEncoder.GetMaxCompressedLength(json.Length);
        if (output.Length < room) output = new byte[room];
        if (!BrotliEncoder.TryCompress(json, output, out int written, quality: 1, window: 22)) throw new InvalidOperationException("A message did not compress.");
        return output.AsSpan(0, written);
    }

    /// <summary>Decompresses into <paramref name="output"/>, growing it up to a limit no real message reaches, and returns the decompressed part.</summary>
    private static ReadOnlySpan<byte> Decompress(ReadOnlySpan<byte> packed, ref byte[] output) {
        int length;
        // A buffer too small and corrupt data both fail, so the buffer grows only up to the limit.
        while (!BrotliDecoder.TryDecompress(packed, output, out length)) {
            if (output.Length >= MaxUpdate) { output = new byte[1 << 16]; throw new JsonException("A message did not decompress."); }
            output = new byte[Math.Max(output.Length * 2, 1 << 16)];
        }
        return output.AsSpan(0, length);
    }

    /// <summary>Reads the fields of two entries and checks that both objects have the same names in the same order.</summary>
    private bool SameOrderedFields(ReadOnlySpan<byte> now, ReadOnlySpan<byte> then) {
        if (!Fields(now, nowFields) || !Fields(then, thenFields) || nowFields.Count != thenFields.Count) return false;
        for (int i = 0; i < nowFields.Count; i++)
            if (!Name(now, nowFields[i]).SequenceEqual(Name(then, thenFields[i]))) return false;
        return true;
    }

    /// <summary>
    /// Writes only the changed values when an object keeps its field names and order.
    /// Sending the whole entry when fields come, go or move keeps the guest's copy in the host's field order.
    /// </summary>
    private bool WritePatch(EntryKey key, byte[] now, byte[] then) {
        if (!SameOrderedFields(now, then)) return false;
        Span<byte> name = stackalloc byte[EntryKey.MaxName];
        updateWriter.WriteStartObject(name[..key.Format(name, true)]);
        for (int i = 0; i < nowFields.Count; i++) {
            var field = nowFields[i];
            var value = Value(now, field);
            if (Value(then, thenFields[i]).SequenceEqual(value)) continue;
            updateWriter.WritePropertyName(Name(now, field));
            updateWriter.WriteRawValue(value, skipInputValidation: true);
        }
        updateWriter.WriteEndObject();
        return true;
    }

    /// <summary>
    /// The entries an update brings, starting from the ones of <paramref name="baseline"/>, or from nothing when the update is the whole world.
    /// Untouched entries keep the baseline's arrays.
    /// </summary>
    public Snapshot Merge(Snapshot? baseline, ReadOnlySpan<byte> update) {
        var json = Decompress(update, ref unpacked);
        var snapshot = Empty();
        if (baseline != null) foreach (var (key, value) in baseline) snapshot[key] = value;
        var reader = new Utf8JsonReader(json);
        reader.Read();
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName) {
            if (!EntryKey.TryParse(reader.ValueSpan, out var key, out bool patched)) throw new JsonException("Unknown update entry.");
            reader.Read();
            int start = (int)reader.TokenStartIndex;
            bool gone = reader.TokenType == JsonTokenType.Null;
            reader.Skip();
            var value = unpacked.AsMemory(start, (int)reader.BytesConsumed - start);
            if (gone) snapshot.Remove(key);
            else if (!patched) snapshot[key] = value.ToArray();
            else snapshot[key] = snapshot.TryGetValue(key, out var entry) ? Patch(entry, value) : throw new JsonException("A patch names an entry the update builds on does not have.");
        }
        return snapshot;
    }

    /// <summary>An object entry with the fields of <paramref name="changes"/> replaced.</summary>
    private byte[] Patch(byte[] entry, ReadOnlyMemory<byte> changes) {
        var change = changes.Span;
        if (!Fields(entry, thenFields) || !Fields(change, patchFields)) throw new JsonException("A patch must change an object entry.");
        BeginMerge();
        int next = 0;
        foreach (var field in thenFields) {
            var fieldName = Name(entry, field);
            var value = Value(entry, field);
            if (next < patchFields.Count && fieldName.SequenceEqual(Name(change, patchFields[next])))
                value = Value(change, patchFields[next++]);
            mergedWriter.WritePropertyName(fieldName);
            mergedWriter.WriteRawValue(value, skipInputValidation: true);
        }
        if (next < patchFields.Count) MergeUnorderedFields(entry, changes);
        mergedWriter.WriteEndObject();
        mergedWriter.Flush();
        return merged.WrittenSpan.ToArray();
    }

    private void BeginMerge() {
        merged.ResetWrittenCount(); mergedWriter.Reset(merged);
        mergedWriter.WriteStartObject();
    }

    private readonly Dictionary<ReadOnlyMemory<byte>, Range> patchByName = new(new FieldNameComparer());

    /// <summary>Merges a patch written in a different field order while keeping the baseline's order.</summary>
    private void MergeUnorderedFields(byte[] entry, ReadOnlyMemory<byte> changes) {
        try {
            foreach (var field in patchFields) patchByName.TryAdd(changes.Slice(field.NameStart, field.NameLength), field);
            BeginMerge();
            foreach (var field in thenFields) {
                var name = entry.AsMemory(field.NameStart, field.NameLength);
                var value = patchByName.TryGetValue(name, out var replacement) ? Value(changes.Span, replacement) : Value(entry, field);
                mergedWriter.WritePropertyName(name.Span);
                mergedWriter.WriteRawValue(value, skipInputValidation: true);
            }
        } finally {
            patchByName.Clear();
        }
    }

    private sealed class FieldNameComparer : IEqualityComparer<ReadOnlyMemory<byte>> {
        public bool Equals(ReadOnlyMemory<byte> a, ReadOnlyMemory<byte> b) => a.Span.SequenceEqual(b.Span);

        public int GetHashCode(ReadOnlyMemory<byte> name) {
            var hash = new HashCode();
            hash.AddBytes(name.Span);
            return hash.ToHashCode();
        }
    }

    private readonly List<(Range Field, int Number)> changedNumbers = new();
    // Where a field's name and raw value lie in its entry.
    private readonly record struct Range(int NameStart, int NameLength, int ValueStart, int ValueLength);

    /// <summary>Lists an object entry's fields, or returns false when the entry is not an object.</summary>
    private static bool Fields(ReadOnlySpan<byte> json, List<Range> fields) {
        fields.Clear();
        var reader = new Utf8JsonReader(json);
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject) return false;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName) {
            int nameStart = (int)reader.TokenStartIndex + 1, nameLength = reader.ValueSpan.Length;
            reader.Read();
            int valueStart = (int)reader.TokenStartIndex;
            reader.Skip();
            fields.Add(new Range(nameStart, nameLength, valueStart, (int)reader.BytesConsumed - valueStart));
        }
        return true;
    }

    private static ReadOnlySpan<byte> Name(ReadOnlySpan<byte> json, Range field) => json.Slice(field.NameStart, field.NameLength);
    private static ReadOnlySpan<byte> Value(ReadOnlySpan<byte> json, Range field) => json.Slice(field.ValueStart, field.ValueLength);

    /// <summary>The number properties of a type, which an update can set without reading a new object.</summary>
    private static class Numbers<T> where T : class {
        public delegate void Setter(T target, ref Utf8JsonReader value);
        public static readonly (byte[] Name, Setter Set)[] All = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.SetMethod is { IsPublic: true } && (p.PropertyType == typeof(float) || p.PropertyType == typeof(float?)
                || p.PropertyType == typeof(double) || p.PropertyType == typeof(int)))
            .Select(p => (Encoding.UTF8.GetBytes(p.Name), Make(p))).ToArray();

        private static Setter Make(PropertyInfo property) {
            if (property.PropertyType == typeof(float)) { var set = property.SetMethod!.CreateDelegate<Action<T, float>>(); return (T target, ref Utf8JsonReader value) => set(target, value.GetSingle()); }
            if (property.PropertyType == typeof(float?)) {
                var set = property.SetMethod!.CreateDelegate<Action<T, float?>>();
                return (T target, ref Utf8JsonReader value) => set(target, value.TokenType == JsonTokenType.Null ? null : value.GetSingle());
            }
            if (property.PropertyType == typeof(double)) { var set = property.SetMethod!.CreateDelegate<Action<T, double>>(); return (T target, ref Utf8JsonReader value) => set(target, value.GetDouble()); }
            var whole = property.SetMethod!.CreateDelegate<Action<T, int>>();
            return (T target, ref Utf8JsonReader value) => whole(target, value.GetInt32());
        }

        /// <summary>The place in <see cref="All"/> of the number property with this name, or -1.</summary>
        public static int Of(ReadOnlySpan<byte> name) {
            for (int i = 0; i < All.Length; i++) if (All[i].Name.AsSpan().SequenceEqual(name)) return i;
            return -1;
        }
    }

    /// <summary>
    /// Applies changed numbers in place when the two entries have the same field names in the same order.
    /// If the field names or order change, or a changed value is not a number, leaves the target for the full entry to replace.
    /// </summary>
    public bool SetNumbers<T>(T target, ReadOnlySpan<byte> then, ReadOnlySpan<byte> now) where T : class {
        if (!SameOrderedFields(now, then)) return false;
        changedNumbers.Clear();
        Range? boatMotion = null;
        (Range Then, Range Now)? ratMotion = null;
        for (int i = 0; i < nowFields.Count; i++) {
            var field = nowFields[i];
            if (Value(then, thenFields[i]).SequenceEqual(Value(now, field))) continue;
            var name = Name(now, field);
            if (target is Thing { Boat: not null } && name.SequenceEqual("Boat"u8)) { boatMotion = field; continue; }
            if (target is RatBurrow { Rat: not null } && name.SequenceEqual("Rat"u8)) { ratMotion = (thenFields[i], field); continue; }
            int number = Numbers<T>.Of(name);
            if (number < 0) return false;
            changedNumbers.Add((field, number));
        }
        // A roaming update changes only the resident. The nested read can reuse the field buffers because this read is done.
        if (ratMotion is { } resident && target is RatBurrow { Rat: { } rat })
            return changedNumbers.Count == 0 && SetNumbers(rat, Value(then, resident.Then), Value(now, resident.Now));
        if (boatMotion is Range motion && target is Thing { Boat: { } boat }) {
            // The compact writer leaves zeros out. A hull that slows to a stop must drop the previous update's speed.
            boat.Heading = boat.Speed = boat.TurnSpeed = boat.LaunchLeft = boat.RoughSeconds = 0;
            boat.Helm = boat.Thrust = boat.PierId = boat.Berth = boat.FishingNet = 0;
            var reader = new Utf8JsonReader(Value(now, motion));
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject) return false;
            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName) {
                int number = Numbers<BoatState>.Of(reader.ValueSpan);
                if (number < 0 || !reader.Read() || reader.TokenType != JsonTokenType.Number) return false;
                Numbers<BoatState>.All[number].Set(boat, ref reader);
            }
        }
        foreach (var (field, number) in changedNumbers) {
            var reader = new Utf8JsonReader(Value(now, field));
            reader.Read();
            Numbers<T>.All[number].Set(target, ref reader);
        }
        return true;
    }

    /// <summary>Sets the world's clock from its entry.</summary>
    public static void ReadClock(SaveState s, byte[] json) {
        var reader = new Utf8JsonReader(json);
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject) throw new JsonException("The clock must be an object.");
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName) {
            bool time = reader.ValueTextEquals("Time"u8), played = reader.ValueTextEquals("PlaySeconds"u8);
            if (!reader.Read() || reader.TokenType != JsonTokenType.Number || !(time || played)) throw new JsonException("Unknown clock field.");
            float seconds = reader.GetSingle();
            if (!float.IsFinite(seconds) || seconds < 0) throw new JsonException("The clock must be a time.");
            if (time) s.Time = seconds; else s.PlaySeconds = seconds;
        }
    }

    /// <summary>The world's own fields from a state entry, in a new object without a fog map.</summary>
    public static SaveState ReadState(byte[] json) => JsonSerializer.Deserialize(json, StateInfo) ?? throw new JsonException("Empty state");

    public static T Read<T>(byte[] json) => JsonSerializer.Deserialize<T>(json, Compact) ?? throw new JsonException("Empty entry");

    /// <summary>Packs a value whole, for the welcome's fog.</summary>
    public static byte[] Pack<T>(T value) {
        var output = Array.Empty<byte>();
        return Compress(JsonSerializer.SerializeToUtf8Bytes(value, Compact), ref output).ToArray();
    }

    public static T Unpack<T>(byte[] packed) {
        var output = new byte[Math.Max(packed.Length * 4, 1 << 16)];
        return JsonSerializer.Deserialize<T>(Decompress(packed, ref output), Compact) ?? throw new JsonException("Empty message");
    }
}
