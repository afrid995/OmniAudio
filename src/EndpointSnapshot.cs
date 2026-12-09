using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace OmniAudio
{
    internal sealed class EndpointInfo
    {
        internal string Id { get; private set; }
        internal string Name { get; private set; }
        internal string Description { get; private set; }
        internal string Adapter { get; private set; }
        internal string Enumerator { get; private set; }
        internal uint State { get; private set; }
        internal uint? FormFactor { get; private set; }
        internal EndpointInfo(string id, string name, uint state, string description, string adapter, string enumerator, uint? formFactor)
        {
            if (String.IsNullOrWhiteSpace(id)) throw new ArgumentException("Endpoint ID is required");
            Id = id; Name = name; State = state; Description = description;
            Adapter = adapter; Enumerator = enumerator; FormFactor = formFactor;
        }
        internal bool SameAs(EndpointInfo other)
        {
            return other != null && Id == other.Id && Name == other.Name && State == other.State &&
                Description == other.Description && Adapter == other.Adapter && Enumerator == other.Enumerator && FormFactor == other.FormFactor;
        }
    }
    internal sealed class EndpointSnapshot
    {
        internal long Version { get; private set; }
        internal DateTime ObservedUtc { get; private set; }
        internal bool IsStale { get; private set; }
        internal ReadOnlyCollection<EndpointInfo> Endpoints { get; private set; }
        // Console, Multimedia, Communications; null means no default or unavailable (see Errors).
        internal ReadOnlyCollection<string> DefaultIds { get; private set; }
        internal ReadOnlyCollection<string> Errors { get; private set; }
        internal EndpointSnapshot(long version, DateTime observedUtc, bool stale,
            IEnumerable<EndpointInfo> endpoints, IEnumerable<string> defaults, IEnumerable<string> errors)
        {
            Version = version; ObservedUtc = observedUtc; IsStale = stale;
            List<EndpointInfo> ordered = new List<EndpointInfo>(endpoints);
            ordered.Sort(delegate(EndpointInfo a, EndpointInfo b) { return StringComparer.OrdinalIgnoreCase.Compare(a.Id, b.Id); });
            for (int i = 1; i < ordered.Count; i++)
                if (String.Equals(ordered[i - 1].Id, ordered[i].Id, StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Duplicate endpoint ID in snapshot");
            Endpoints = ordered.AsReadOnly();
            List<string> roles = new List<string>(defaults);
            if (roles.Count != 3) throw new ArgumentException("Exactly three default roles are required");
            DefaultIds = roles.AsReadOnly(); Errors = new List<string>(errors).AsReadOnly();
        }
        internal EndpointSnapshot AtVersion(long version)
        {
            return new EndpointSnapshot(version, ObservedUtc, IsStale, Endpoints, DefaultIds, Errors);
        }
        internal EndpointSnapshot Failed(string error)
        {
            // Retain last-known devices/time explicitly as stale; never fabricate an empty success.
            return new EndpointSnapshot(Version, ObservedUtc, true, Endpoints, DefaultIds, new string[] { error });
        }
        internal bool SameContent(EndpointSnapshot other)
        {
            if (other == null || IsStale != other.IsStale || Endpoints.Count != other.Endpoints.Count || Errors.Count != other.Errors.Count) return false;
            for (int i = 0; i < Endpoints.Count; i++) if (!Endpoints[i].SameAs(other.Endpoints[i])) return false;
            for (int i = 0; i < 3; i++) if (DefaultIds[i] != other.DefaultIds[i]) return false;
            for (int i = 0; i < Errors.Count; i++) if (Errors[i] != other.Errors[i]) return false;
            return true;
        }
    }
}
