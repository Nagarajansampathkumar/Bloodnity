using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bloodnity
{
    // Editor-only registration. Factories live for one domain; object bindings live for one connection.
    public static class LiveAdapters
    {
        static readonly Dictionary<string,Func<Component,Bridge.Field>> factories = new Dictionary<string,Func<Component,Bridge.Field>>();

        /// Register one live-only parameter from a project Editor script at domain initialization.
        /// Predicates and getters must be side-effect free. The setter must update the owner synchronously.
        public static void RegisterFloat<T>(string property, string unit, float min, float max,
            Predicate<T> eligible, Func<T,float> read, Action<T,float> write) where T : MonoBehaviour
        {
            if (string.IsNullOrWhiteSpace(property) || string.IsNullOrWhiteSpace(unit) ||
                !float.IsFinite(min) || !float.IsFinite(max) || min>=max ||
                eligible==null || read==null || write==null)
                throw new ArgumentException("Expected a named field, unit, finite bounds and explicit owner accessors.");
            if (property=="camera.fieldOfView" || property=="light.intensity" || factories.ContainsKey(property))
                throw new InvalidOperationException("Duplicate Bloodnity property: "+property);
            factories.Add(property, component => component is T owner ? new Bridge.Field {
                Object=owner, Property=property, Unit=unit, Min=min, Max=max,
                Eligible=()=>owner.isActiveAndEnabled && eligible(owner),
                Read=()=>read(owner), Write=value=>write(owner,value)
            } : null);
        }

        internal static IEnumerable<Bridge.Field> Bind(Component owner)
        {
            foreach (var factory in factories.Values)
            {
                var field=factory(owner);
                if (field!=null && field.Valid) yield return field;
            }
        }
    }
}
