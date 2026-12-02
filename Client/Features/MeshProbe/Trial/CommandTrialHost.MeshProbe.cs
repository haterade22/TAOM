using System;
using System.Collections.Generic;
using System.IO;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TAOM.Features.MeshProbe;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>The mesh_probe step's window onto the engine (#1676): the metamesh lookup by name, the entities that show the metameshes that exist, and the picture. The entities go in the scene and nowhere else.</summary>
internal sealed partial class CommandTrialHost
{
    /// <summary>The same reason the field camp passes (<c>CampLayoutBuilder.EntityRemoveReason</c>).</summary>
    private const int MeshProbeRemoveReason = 0;

    private readonly List<GameEntity> _meshProbeEntities = new();

    public MeshProbeNames? MeshProbeList => CommandTrialRun.Options?.MeshProbe;

    public string? MeshProbeProblem => CommandTrialRun.Options == null ? MeshProbeTrialRules.NoNames : CommandTrialRun.Options.MeshProbeProblem;

    /// <summary>A name the engine does not have gives null, not an exception and not a popup (<c>MetaMesh.cs:91</c>, <c>NativeObject.cs:185-196</c>; vanilla tests it the same way at <c>ItemObjectViewExtensions.cs:45-47</c>).</summary>
    public MeshProbeReading MeshProbeLook(string name)
    {
        MetaMesh? metaMesh = MetaMesh.GetCopy(name, showErrors: false, mayReturnNull: true);
        if (metaMesh is null)
            return new MeshProbeReading(name, false, 0, 0);

        var meshes = metaMesh.MeshCount;
        long faces = 0;
        for (var i = 0; i < meshes; i++)
        {
            Mesh? mesh = metaMesh.GetMeshAtIndex(i);
            if (mesh is not null)
                faces += mesh.GetFaceCount();
        }

        return new MeshProbeReading(name, true, meshes, (int)Math.Min(faces, int.MaxValue));
    }

    public int MeshProbePlace(IReadOnlyList<string> names)
    {
        NoteWrite("CommandTrialHost.MeshProbePlace");
        MeshProbeRemove();
        var scene = _mission.Scene;
        if (scene == null || names.Count == 0 || !TryMeshProbeRow(out var centre, out var toCamera, out var right))
            return 0;

        var offsets = MeshProbeTrialRules.RowOffsets(names.Count);
        for (var i = 0; i < names.Count; i++)
            PlaceMeshProbe(scene, names[i], centre + right * offsets[i], toCamera);
        return _meshProbeEntities.Count;
    }

    /// <summary>Makes one entity for the name. An entity that fails before it is listed is removed here, since no later removal could reach it, and the step counts one entity fewer.</summary>
    private void PlaceMeshProbe(Scene scene, string name, Vec3 at, Vec3 toCamera)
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

            entity.AddMultiMesh(metaMesh);
            var frame = MatrixFrame.Identity;
            frame.rotation = Mat3.CreateMat3WithForward(in toCamera);
            frame.origin = at;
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
    /// <see cref="MeshProbeTrialRules.KeptRowMetres"/> from his chest toward the camera, so it stands at chest height; with none it is the point 5 m along the camera's look, so it is in the middle of the picture at any height of
    /// the Seat's camera (it enters 22 m up, <c>SeatCameraMath.EntryHeight</c>).
    /// </summary>
    private bool TryMeshProbeRow(out Vec3 centre, out Vec3 toCamera, out Vec3 right)
    {
        centre = default;
        toCamera = default;
        right = default;
        var camera = _screen.CombatCamera;
        if (camera == null)
            return false;

        var origin = camera.Position;
        var look = camera.Direction;
        var ahead = new Vec3(look.x, look.y, 0f);
        if (_session.Keep == SeatKeepKind.Soldier)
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
        centre = origin + look * MeshProbeTrialRules.DistanceMetres;
        return true;
    }
}
