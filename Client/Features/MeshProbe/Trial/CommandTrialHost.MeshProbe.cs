using System;
using System.Collections.Generic;
using System.IO;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TAOM.Features.MeshProbe;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>The mesh_probe step's window onto the engine (#1676): the metamesh lookup by name, the entities that show the metameshes that exist (one for each level when levels are asked), and the picture. The entities go in the scene and nowhere else.</summary>
internal sealed partial class CommandTrialHost
{
    /// <summary>The same reason the field camp passes (<c>CampLayoutBuilder.EntityRemoveReason</c>).</summary>
    private const int MeshProbeRemoveReason = 0;

    private readonly List<GameEntity> _meshProbeEntities = new();

    public MeshProbeNames? MeshProbeList => CommandTrialRun.Options?.MeshProbe;

    public string? MeshProbeProblem => CommandTrialRun.Options == null ? MeshProbeTrialRules.NoNames : CommandTrialRun.Options.MeshProbeProblem;

    public MeshProbeLevelAsk MeshProbeLevels => CommandTrialRun.Options?.MeshProbeLevels ?? default;

    public MeshProbeFov MeshProbeFieldOfView
    {
        get
        {
            var camera = _screen.CombatCamera;
            return camera == null ? default : new MeshProbeFov(camera.GetFovHorizontal(), camera.GetFovVertical());
        }
    }

    /// <summary>A name the engine does not have gives null, not an exception and not a popup (<c>MetaMesh.cs:91</c>, <c>NativeObject.cs:185-196</c>; vanilla tests it the same way at <c>ItemObjectViewExtensions.cs:45-47</c>).</summary>
    public MeshProbeReading MeshProbeLook(string name, bool withLevels)
    {
        MetaMesh? metaMesh = MetaMesh.GetCopy(name, showErrors: false, mayReturnNull: true);
        if (metaMesh is null)
            return new MeshProbeReading(name, false, 0, 0);

        var meshes = metaMesh.MeshCount;
        long faces = 0;
        var facts = new List<MeshProbeMeshFact>();
        Material? defaultMaterial = withLevels ? Material.GetDefaultMaterial() : null;
        for (var i = 0; i < meshes; i++)
        {
            Mesh? mesh = metaMesh.GetMeshAtIndex(i);
            long meshFaces = mesh is null ? 0L : mesh.GetFaceCount();
            faces += meshFaces;
            if (withLevels)
                facts.Add(new MeshProbeMeshFact(unchecked((uint)metaMesh.GetLodMaskForMeshAtIndex(i)), meshFaces, HasNoRealMaterial(mesh, defaultMaterial)));
        }

        var total = (int)Math.Min(faces, int.MaxValue);
        return withLevels ? new MeshProbeReading(name, true, meshes, total, MeshProbeLevelRules.LevelsOf(facts), MeshProbeBoxOf(metaMesh)) : new MeshProbeReading(name, true, meshes, total);
    }

    /// <summary>A mesh with no material, or the engine's default one: <c>IMesh.GetMaterial</c> gives the pointer the mesh holds (null for none) and <c>IMaterial.GetDefaultMaterial</c> the global default, so the two compare by pointer.</summary>
    private static bool HasNoRealMaterial(Mesh? mesh, Material? defaultMaterial)
    {
        Material? material = mesh?.GetMaterial();
        return material is null || (defaultMaterial is not null && material.Pointer == defaultMaterial.Pointer);
    }

    private static MeshProbeBox MeshProbeBoxOf(MetaMesh metaMesh)
    {
        BoundingBox box = metaMesh.GetBoundingBox();
        return new MeshProbeBox(box.min.x, box.min.y, box.min.z, box.max.x, box.max.y, box.max.z);
    }

    public int MeshProbePlace(IReadOnlyList<string> names)
    {
        NoteWrite("CommandTrialHost.MeshProbePlace");
        MeshProbeRemove();
        var scene = _mission.Scene;
        if (scene == null || names.Count == 0 || !TryMeshProbeRow(true, MeshProbeTrialRules.DistanceMetres, out var centre, out var toCamera, out var right, out _))
            return 0;

        var offsets = MeshProbeTrialRules.RowOffsets(names.Count);
        for (var i = 0; i < names.Count; i++)
            PlaceMeshProbe(scene, names[i], centre + right * offsets[i], toCamera);
        return _meshProbeEntities.Count;
    }

    public int MeshProbePlaceLevels(IReadOnlyList<string> names, MeshProbeLayout layout)
    {
        NoteWrite("CommandTrialHost.MeshProbePlaceLevels");
        MeshProbeRemove();
        var scene = _mission.Scene;
        if (scene == null || layout.Copies.Count == 0 || !TryMeshProbeRow(false, layout.DistanceMetres, out var centre, out var toCamera, out var right, out var up))
            return 0;

        foreach (var copy in layout.Copies)
            PlaceMeshProbe(scene, names[copy.NameIndex], centre + right * copy.Right + up * copy.Up, toCamera, copy);
        return _meshProbeEntities.Count;
    }

    /// <summary>
    /// Makes one entity for the name; with a <paramref name="copy"/> it is that copy: the lod bias is set to the copy's level, the entity's enforced maximum level to 0 (<c>IGameEntity.SetEnforcedMaximumLodLevel</c> writes +0x30e, and the entity's
    /// level is the smaller of its distance level and that byte, RVA 0x328E50, so the level the draw adds the bias to is 0 at any distance), the frame is scaled, and the box centre stands on <paramref name="at"/>. The entity holds this metamesh object itself
    /// (<c>IGameEntity.AddMultiMesh</c> links it and clones nothing), so the bias set here is the one the draw reads. An entity that fails before it is listed is removed here, since no later removal could reach it, and the step counts one entity fewer.
    /// </summary>
    private void PlaceMeshProbe(Scene scene, string name, Vec3 at, Vec3 toCamera, MeshProbeCopy? copy = null)
    {
        GameEntity? entity = null;
        try
        {
            MetaMesh? metaMesh = MetaMesh.GetCopy(name, showErrors: false, mayReturnNull: true);
            if (metaMesh is null)
                return;
            entity = GameEntity.CreateEmpty(scene);
            if (entity == null)
                return;

            if (copy is { } level)
                metaMesh.SetLodBias(level.Level);
            entity.AddMultiMesh(metaMesh);
            if (copy is not null)
                entity.SetEnforcedMaximumLodLevel(0);
            var frame = MatrixFrame.Identity;
            frame.rotation = Mat3.CreateMat3WithForward(in toCamera);
            frame.origin = at;
            if (copy is { } scaled)
            {
                frame.rotation.ApplyScaleLocal(scaled.Scale);
                var centre = new Vec3(scaled.CentreX, scaled.CentreY, scaled.CentreZ);
                frame.origin = at - frame.rotation.TransformToParent(in centre);
            }

            entity.SetGlobalFrame(in frame);
            _meshProbeEntities.Add(entity);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("[SeatTrial] mesh probe: no entity for " + name + ": " + ex.Message);
            RemoveMeshProbeEntity(entity);
        }
    }

    public int MeshProbeRemove()
    {
        NoteWrite("CommandTrialHost.MeshProbeRemove");
        var removed = 0;
        foreach (var entity in _meshProbeEntities)
        {
            if (RemoveMeshProbeEntity(entity))
                removed++;
        }

        _meshProbeEntities.Clear();
        return removed;
    }

    private bool RemoveMeshProbeEntity(GameEntity? entity)
    {
        if (entity == null)
            return false;
        try
        {
            entity.Remove(MeshProbeRemoveReason);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("[SeatTrial] mesh probe: an entity could not be removed: " + ex.Message);
            return false;
        }
    }

    public bool MeshProbePicture(string fileName)
    {
        try
        {
            Screenshot(fileName);
            return true;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            _logger.LogWarning("[SeatTrial] mesh probe: the picture " + fileName + " was refused: " + ex.Message);
            return false;
        }
    }

    /// <summary>
    /// The middle of the row, the direction the entities face (toward the camera, level) and the row's axis (the viewer's right). With a soldier kept (and alive) the middle is
    /// <see cref="MeshProbeTrialRules.KeptRowMetres"/> from his chest toward the camera, so it stands at chest height; with none, or with <paramref name="mayFollowKept"/> false, it is the point <paramref name="metres"/> along the camera's look, so it is in the middle of the picture at any height of
    /// the Seat's camera (it enters 22 m up, <c>SeatCameraMath.EntryHeight</c>). The last axis is the row stack's: world up for a kept soldier, and with the camera's look the camera's own up (right cross look), since the Seat looks down.
    /// </summary>
    private bool TryMeshProbeRow(bool mayFollowKept, float metres, out Vec3 centre, out Vec3 toCamera, out Vec3 right, out Vec3 up)
    {
        centre = default;
        toCamera = default;
        right = default;
        up = new Vec3(0f, 0f, 1f);
        var camera = _screen.CombatCamera;
        if (camera == null)
            return false;

        var origin = camera.Position;
        var look = camera.Direction;
        var ahead = new Vec3(look.x, look.y, 0f);
        if (mayFollowKept && _session.Keep == SeatKeepKind.Soldier)
        {
            var kept = _adapter.ReadKept();
            if (!kept.Gone)
            {
                var toSoldier = new Vec3(kept.X - origin.x, kept.Y - origin.y, 0f);
                var away = toSoldier.Length;
                if (away > 0.001f)
                {
                    ahead = toSoldier;
                    ahead.Normalize();
                    toCamera = -ahead;
                    right = new Vec3(ahead.y, -ahead.x, 0f);
                    centre = new Vec3(kept.X, kept.Y, kept.Z) + toCamera * MeshProbeTrialRules.KeptRowMetres(away);
                    return true;
                }
            }
        }

        if (!(look.Length > 0.001f))
            return false;
        if (!(ahead.Length > 0.001f))
            ahead = new Vec3(0f, 1f, 0f);
        ahead.Normalize();
        toCamera = -ahead;
        right = new Vec3(ahead.y, -ahead.x, 0f);
        centre = origin + look * metres;
        up = Vec3.CrossProduct(right, look);
        up.Normalize();
        return true;
    }
}
