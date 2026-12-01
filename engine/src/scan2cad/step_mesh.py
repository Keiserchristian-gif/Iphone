"""Netz → B-Rep → STEP: Dreiecksnetz als ebene Flächen in eine STEP-Datei schreiben."""
from contextlib import contextmanager
from pathlib import Path

import numpy as np
import trimesh
from OCP.BRep import BRep_Builder
from OCP.BRepBuilderAPI import BRepBuilderAPI_MakeEdge, BRepBuilderAPI_MakeFace
from OCP.BRepGProp import BRepGProp
from OCP.gp import gp_Dir, gp_Pln, gp_Pnt
from OCP.GProp import GProp_GProps
from OCP.IFSelect import IFSelect_RetDone
from OCP.Interface import Interface_Static
from OCP.Message import Message, Message_Gravity, Message_PrinterOStream
from OCP.Precision import Precision
from OCP.STEPControl import STEPControl_AsIs, STEPControl_Writer
from OCP.TopoDS import (
    TopoDS_Compound,
    TopoDS_Edge,
    TopoDS_Shape,
    TopoDS_Shell,
    TopoDS_Solid,
    TopoDS_Vertex,
    TopoDS_Wire,
)

from scan2cad.errors import EngineError


def mesh_to_shape(mesh: trimesh.Trimesh) -> TopoDS_Shape:
    """Baut aus dem Netz eine B-Rep: ein ebenes Face pro Dreieck.

    Deckungsgleiche Punkte werden zusammengeführt; Vertices und Kanten werden
    zwischen benachbarten Dreiecken geteilt (pro Netzpunkt ein `TopoDS_Vertex`,
    pro Netzkante eine `TopoDS_Edge`). Je zusammenhängendem Netzteil entsteht
    bei geschlossenem Teil ein `TopoDS_Solid`, sonst eine `TopoDS_Shell`.
    Ein Teil → diese Form, mehrere Teile → `TopoDS_Compound` daraus.
    """
    if len(mesh.faces) == 0:
        raise EngineError("empty_mesh", "Das Netz enthält keine Dreiecke.")
    merged = trimesh.Trimesh(mesh.vertices, mesh.faces, process=False)
    merged.merge_vertices()

    components = trimesh.graph.connected_components(
        merged.face_adjacency, nodes=np.arange(len(merged.faces))
    )
    if len(components) == 1:
        return _component_to_shape(merged)

    builder = BRep_Builder()
    compound = TopoDS_Compound()
    builder.MakeCompound(compound)
    for faces in components:
        builder.Add(compound, _component_to_shape(merged.submesh([faces], append=True)))
    return compound


def _component_to_shape(mesh: trimesh.Trimesh) -> TopoDS_Shape:
    """Zusammenhängendes Netz → `TopoDS_Solid` (geschlossen) oder `TopoDS_Shell`."""
    vertices = np.asarray(mesh.vertices, dtype=float)
    faces = np.asarray(mesh.faces, dtype=np.int64)

    tri = vertices[faces]
    sides = tri[:, [1, 2, 0]] - tri
    normals = np.cross(sides[:, 0], -sides[:, 2])
    lengths = np.linalg.norm(normals, axis=1)
    tol = Precision.Confusion_s()
    if np.any(np.linalg.norm(sides, axis=2) <= tol) or np.any(lengths <= tol * tol):
        raise EngineError(
            "step_conversion_failed",
            "Das Netz enthält entartete Dreiecke und kann nicht als STEP exportiert werden.",
        )
    normals /= lengths[:, None]

    builder = BRep_Builder()
    try:
        topo_vertices = []
        for x, y, z in vertices.tolist():
            v = TopoDS_Vertex()
            builder.MakeVertex(v, gp_Pnt(x, y, z), tol)
            topo_vertices.append(v)

        edges = {}

        def edge(i: int, j: int) -> TopoDS_Edge:
            key = (i, j) if i < j else (j, i)
            e = edges.get(key)
            if e is None:
                e = BRepBuilderAPI_MakeEdge(topo_vertices[key[0]], topo_vertices[key[1]]).Edge()
                edges[key] = e
            return e if i < j else e.Reversed()

        shell = TopoDS_Shell()
        builder.MakeShell(shell)
        for (a, b, c), (nx, ny, nz) in zip(faces.tolist(), normals.tolist()):
            wire = TopoDS_Wire()
            builder.MakeWire(wire)
            builder.Add(wire, edge(a, b))
            builder.Add(wire, edge(b, c))
            builder.Add(wire, edge(c, a))
            wire.Closed(True)
            # Ebene mit der Dreiecksnormale: Face zeigt in Richtung der Netznormale.
            plane = gp_Pln(gp_Pnt(*vertices[a]), gp_Dir(nx, ny, nz))
            builder.Add(shell, BRepBuilderAPI_MakeFace(plane, wire, True).Face())
    except Exception as exc:  # OCCT-Ausnahmen (z. B. StdFail_NotDone) in OCP ohne gemeinsame Basis
        raise EngineError(
            "step_conversion_failed",
            f"Das Netz konnte nicht in einen CAD-Körper umgewandelt werden: {exc}",
        ) from exc

    if not mesh.is_watertight:
        return shell

    shell.Closed(True)
    solid = _solid_from_shell(builder, shell)
    if _volume(solid) < 0:
        solid = _solid_from_shell(builder, shell.Reversed())
    return solid


def _solid_from_shell(builder: BRep_Builder, shell) -> TopoDS_Solid:
    solid = TopoDS_Solid()
    builder.MakeSolid(solid)
    builder.Add(solid, shell)
    return solid


def _volume(shape: TopoDS_Shape) -> float:
    props = GProp_GProps()
    BRepGProp.VolumeProperties_s(shape, props)
    return props.Mass()


def write_step(shape: TopoDS_Shape, path: str | Path) -> None:
    """Schreibt die Form als STEP AP214 mit Einheit Millimeter."""
    path = Path(path)
    Interface_Static.SetCVal_s("write.step.schema", "AP214IS")
    Interface_Static.SetCVal_s("write.step.unit", "MM")
    writer = STEPControl_Writer()
    try:
        with _occt_warnings_to_stderr():
            ok = writer.Transfer(shape, STEPControl_AsIs) == IFSelect_RetDone
            ok = ok and writer.Write(str(path)) == IFSelect_RetDone
    except Exception as exc:  # OCCT-Ausnahmen in OCP ohne gemeinsame Basis
        raise EngineError(
            "step_write_failed",
            f"Die STEP-Datei konnte nicht geschrieben werden: {path} ({exc})",
        ) from exc
    if not ok or not path.is_file():
        raise EngineError(
            "step_write_failed",
            f"Die STEP-Datei konnte nicht geschrieben werden: {path}",
        )


@contextmanager
def _occt_warnings_to_stderr():
    """OCCT-Meldungen während des Blocks nur ab Warnstufe und auf stderr ausgeben.

    Der STEP-Writer schreibt sonst Fortschrittsmeldungen auf stdout, wo die
    Kommandozeile ihr Ergebnis-JSON ausgibt.
    """
    messenger = Message.DefaultMessenger_s()
    saved = list(messenger.Printers())
    for printer in saved:
        messenger.RemovePrinter(printer)
    stderr_printer = Message_PrinterOStream("cerr", False, Message_Gravity.Message_Warning)
    stderr_printer.SetToColorize(False)
    messenger.AddPrinter(stderr_printer)
    try:
        yield
    finally:
        messenger.RemovePrinter(stderr_printer)
        for printer in saved:
            messenger.AddPrinter(printer)
