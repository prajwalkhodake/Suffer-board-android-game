using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Skyrift.Data;

namespace Skyrift.Services.Save
{
    /// <summary>
    /// JSON codec for one typed slice (TECH_DOC §4.15 extension point). A slice is serialized as its own
    /// JSON node, so a broken slice decodes to its default without taking the other seven with it.
    /// </summary>
    public sealed class SaveSliceCodec<TSlice> : ISaveSliceCodec where TSlice : class, new()
    {
        private readonly Func<TSlice> _defaultFactory;

        public string SliceName { get; }

        public SaveSliceCodec(string sliceName, Func<TSlice> defaultFactory = null)
        {
            SliceName = sliceName ?? throw new ArgumentNullException(nameof(sliceName));
            _defaultFactory = defaultFactory;
        }

        public object CreateDefault() => _defaultFactory != null ? _defaultFactory() : new TSlice();

        public object Deserialize(string json)
        {
            if (string.IsNullOrEmpty(json)) return CreateDefault();
            TSlice slice = JsonConvert.DeserializeObject<TSlice>(json);
            return slice ?? CreateDefault();
        }

        public string Serialize(object slice)
        {
            if (slice is TSlice typed) return JsonConvert.SerializeObject(typed, Formatting.None);
            return JsonConvert.SerializeObject(CreateDefault(), Formatting.None);
        }
    }

    /// <summary>The shipped slice codecs, one per <see cref="SaveSlice"/> (TECH_DOC §4.15, §5.15).</summary>
    public static class SaveSliceCodecs
    {
        public static IReadOnlyList<ISaveSliceCodec> CreateDefault()
        {
            return new ISaveSliceCodec[]
            {
                new SaveSliceCodec<EconomySlice>(SaveSliceNames.Economy),
                new SaveSliceCodec<OwnershipSlice>(SaveSliceNames.Ownership),
                new SaveSliceCodec<ProgressionSlice>(SaveSliceNames.Progression),
                new SaveSliceCodec<SettingsSlice>(SaveSliceNames.Settings),
                new SaveSliceCodec<StatsSlice>(SaveSliceNames.Stats),
                new SaveSliceCodec<MissionsSlice>(SaveSliceNames.Missions),
                new SaveSliceCodec<EventsSlice>(SaveSliceNames.Events),
                new SaveSliceCodec<RunSlice>(SaveSliceNames.Run)
            };
        }
    }
}
