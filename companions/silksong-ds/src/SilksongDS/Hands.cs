// Lets the companion work its own copy of the map without the game noticing.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SilksongDS
{
    /// <summary>
    /// The game's map code reaches past its own object: every pin is in one shared list, a new pin raises "map updated", and
    /// opening or closing a map switches the display on the main screen. Everything done to the copy goes through Off(), which
    /// swaps the pin lists and puts the rest back as it was.
    /// </summary>
    internal sealed class Hands
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly FieldInfo FPins = Need(typeof(MapPin), "_activePins"), FNew = Need(typeof(MapPin), "didActivateNewPin");
        static readonly FieldInfo FSources = Need(typeof(CameraRenderToMesh), "_hasActiveSource"), FSource = Need(typeof(CameraRenderToMesh), "activeSource");
        static readonly FieldInfo FCamera = Need(typeof(CameraRenderToMesh), "targetCamera"), FMesh = Need(typeof(CameraRenderToMesh), "meshRenderer");

        List<MapPin> ours = new List<MapPin>();

        public static FieldInfo Need(Type t, string name)
        {
            var f = t.GetField(name, Any);
            if (f == null) throw new MissingFieldException(t.Name, name);
            return f;
        }

        public void Off(Action work)
        {
            var pins = (List<MapPin>)FPins.GetValue(null);
            var theirs = new List<MapPin>(pins);
            object news = FNew.GetValue(null);
            var cameras = new List<KeyValuePair<Camera, bool>>();
            var meshes = new List<KeyValuePair<GameObject, bool>>();
            foreach (object o in (IEnumerable)FSources.GetValue(null))
            {
                if ((CameraRenderToMesh.ActiveSources)FSource.GetValue(o) != CameraRenderToMesh.ActiveSources.GameMap) continue;
                var cam = (Camera)FCamera.GetValue(o); var mesh = (MeshRenderer)FMesh.GetValue(o);
                if (cam != null) cameras.Add(new KeyValuePair<Camera, bool>(cam, cam.enabled));
                if (mesh != null) meshes.Add(new KeyValuePair<GameObject, bool>(mesh.gameObject, mesh.gameObject.activeSelf));
            }
            pins.Clear(); pins.AddRange(ours);
            try { work(); }
            finally
            {
                ours = new List<MapPin>(pins);
                pins.Clear(); pins.AddRange(theirs);
                FNew.SetValue(null, news);
                foreach (var c in cameras) if (c.Key != null) c.Key.enabled = c.Value;
                foreach (var m in meshes) if (m.Key != null) m.Key.SetActive(m.Value);
            }
        }

        public void Forget() { ours.Clear(); }
    }
}
