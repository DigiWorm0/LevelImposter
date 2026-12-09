using System.Collections.Generic;
using LevelImposter.Core.GarbageCollection;
using LevelImposter.Core.Models;
using LevelImposter.Core.Utils;
using LevelImposter.DB;
using UnityEngine;

namespace LevelImposter.Builders.Other;

public class DecBuilder : IElemBuilder
{
    private const string SKELD_ADMIN_ID = "room-skeldadmin";

    private static readonly List<string> TypesToResetPivot = ["room-dropship"];

    // Rooms whose art is split across several game objects. Names are searched under the room's prefab.
    private static readonly Dictionary<string, string[]> RoomParts = new()
    {
        [SKELD_ADMIN_ID] = ["admin_walls", "map_ComsChairs", "admin_walltop"],
        ["room-skeldreactor"] = ["reactor_wall", "reactor_ceiling", "reactor_toppipe", "reactor_base", "UpperGroundPipes", "UpMidGroundPipes", "LowMidGroundPipes", "LowerGroundPipes", "reactor_wireTop", "reactor_wireBot"],
        ["room-skeldweapons"] = ["weap_platform", "weap_wall", "weap_walltop", "weap_pipeL", "weap_pipeR"],
        ["room-skeldnav"] = ["nav_walls", "nav_walls.png", "nav_chairfront", "nav_chairmid", "nav_chairback"],
        ["room-skeldcomms"] = ["comms_deskbot", "comms_walls", "comms_right_tv", "comms_wallstuff", "comms_left_tv"]
    };

    public void OnBuild(LIElement elem, GameObject obj)
    {
        var isDecoration = elem.type.StartsWith("dec-");
        var isRoom = elem.type.StartsWith("room-");
        if (!(isDecoration || isRoom))
            return;

        // Prefab
        var prefab = PrefabDB.GetObject(elem.type);
        if (prefab == null)
            return;

        // Sprite
        var spriteRenderer = obj.CloneSprite(prefab);

        // Fixes Pivot Offset Bug
        if (TypesToResetPivot.Contains(elem.type))
        {
            var sprite = Sprite.Create(
                spriteRenderer.sprite.texture,
                spriteRenderer.sprite.rect,
                new Vector2(0.5f, 0.5f),
                100,
                0,
                SpriteMeshType.FullRect
            );
            spriteRenderer.sprite = sprite;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            GCHandler.Register(sprite);
        }

        // Extra visual parts for rooms whose walls/furniture are separate objects in the game.
        // Only sprites are copied (no consoles, tasks or animations), so the editor's own
        // objects can be placed instead.
        if (RoomParts.TryGetValue(elem.type, out var partNames))
            foreach (var partName in partNames)
                AddVisualPart(obj, prefab, partName);

        if (elem.type == SKELD_ADMIN_ID)
            AddTableBasePatch(obj);

        if (isRoom)
        {
            obj.layer = (int)Layer.Ship;
            foreach (var child in obj.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = (int)Layer.Ship;
        }
    }

    /// <summary>
    ///     Copies a descendant's sprite (with its position, scale and rotation relative to
    ///     the prefab) onto a new child of the room object.
    /// </summary>
    private static void AddVisualPart(GameObject roomObj, GameObject prefab, string partName)
    {
        var source = FindDescendant(prefab.transform, partName);
        if (source == null)
        {
            LILogger.Warn($"Room part '{partName}' not found under {prefab.name}");
            return;
        }

        var partObj = new GameObject(partName);
        partObj.transform.SetParent(roomObj.transform, false);

        var prefabTransform = prefab.transform;
        var prefabScale = prefabTransform.lossyScale;
        var sourceScale = source.lossyScale;
        partObj.transform.localPosition = prefabTransform.InverseTransformPoint(source.position);
        partObj.transform.localRotation = Quaternion.Inverse(prefabTransform.rotation) * source.rotation;
        partObj.transform.localScale = new Vector3(
            prefabScale.x == 0 ? 1 : sourceScale.x / prefabScale.x,
            prefabScale.y == 0 ? 1 : sourceScale.y / prefabScale.y,
            1
        );

        var sourceRenderer = source.GetComponent<SpriteRenderer>();
        if (sourceRenderer == null)
        {
            LILogger.Warn($"Room part '{partName}' has no SpriteRenderer");
            return;
        }

        var partRenderer = partObj.AddComponent<SpriteRenderer>();
        partRenderer.sprite = sourceRenderer.sprite;
        partRenderer.color = sourceRenderer.color;
        partRenderer.flipX = sourceRenderer.flipX;
        partRenderer.flipY = sourceRenderer.flipY;
        partRenderer.sortingOrder = sourceRenderer.sortingOrder;
    }

    /// <summary>
    ///     Covers the dark map-table base that is baked into the Skeld admin floor sprite,
    ///     since the table itself is not included in this room.
    ///     Measured against the 575x335 floor sprite (100 pixels per unit, centered pivot).
    /// </summary>
    private static void AddTableBasePatch(GameObject roomObj)
    {
        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        texture.SetPixel(0, 0, new Color32(120, 81, 90, 255));
        texture.Apply();
        texture.hideFlags = HideFlags.HideAndDontSave;

        var sprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        GCHandler.Register(sprite);

        var patchObj = new GameObject("TableBasePatch");
        patchObj.transform.SetParent(roomObj.transform, false);
        patchObj.transform.localPosition = new Vector3(0.78f, -0.75f, -0.005f);
        patchObj.transform.localScale = new Vector3(1.99f, 0.23f, 1f);

        var patchRenderer = patchObj.AddComponent<SpriteRenderer>();
        patchRenderer.sprite = sprite;
    }

    private static Transform? FindDescendant(Transform root, string name)
    {
        for (var i = 0; i < root.childCount; i++)
        {
            var child = root.GetChild(i);
            if (child.name == name)
                return child;
            var found = FindDescendant(child, name);
            if (found != null)
                return found;
        }

        return null;
    }
}