import type {
  BridgeComponentDiff,
  BridgeDiffResult,
  BridgeDiffSnapshotInfo,
  BridgeEntDiff,
  BridgePatchCapabilities,
  BridgePatchLaunchManifest,
  BridgePatchModuleIdentity,
  BridgePatchRecord,
} from "../types/patchDiff";
import { bool, isObj, mapArr, num, optStr, str, strArr } from "./decodeCore";

function decodePatchLaunch(raw: unknown): BridgePatchLaunchManifest | null {
  if (!isObj(raw)) return null;

  return {
    schemaVersion: num(raw.schemaVersion),
    projectPath: str(raw.projectPath),
    assemblyPath: str(raw.assemblyPath),
    pdbPath: str(raw.pdbPath),
    assemblySha256: str(raw.assemblySha256),
    pdbSha256: str(raw.pdbSha256),
    moduleMvid: str(raw.moduleMvid),
    projectIdentityHash: str(raw.projectIdentityHash),
    sdkVersion: optStr(raw.sdkVersion),
    codeViewPath: optStr(raw.codeViewPath),
  };
}

function decodePatchModule(raw: unknown): BridgePatchModuleIdentity | null {
  if (!isObj(raw)) return null;

  return {
    name: str(raw.name),
    moduleMvid: str(raw.moduleMvid),
    assemblyPath: str(raw.assemblyPath),
    assemblySha256: str(raw.assemblySha256),
    pdbPath: str(raw.pdbPath),
    pdbSha256: str(raw.pdbSha256),
    projectIdentityHash: str(raw.projectIdentityHash),
    generation: num(raw.generation),
    sourceHash: optStr(raw.sourceHash),
    restartRequired: bool(raw.restartRequired),
  };
}

function decodePatchRecord(raw: unknown): BridgePatchRecord | null {
  if (!isObj(raw)) return null;

  return {
    updateId: str(raw.updateId),
    generation: num(raw.generation),
    moduleName: str(raw.moduleName),
    sourceFile: optStr(raw.sourceFile),
    methodName: optStr(raw.methodName),
    status: str(raw.status),
    timestampUtc: str(raw.timestampUtc),
    warnings: strArr(raw.warnings),
    error: optStr(raw.error),
  };
}

export function decodePatchCapabilities(raw: unknown): BridgePatchCapabilities | null {
  if (!isObj(raw)) return null;

  return {
    supported: bool(raw.supported),
    enabled: bool(raw.enabled),
    disabledReason: optStr(raw.disabledReason),
    runtimeVersion: str(raw.runtimeVersion),
    processId: num(raw.processId),
    maximumDeltaBytes: num(raw.maximumDeltaBytes),
    restartRequired: bool(raw.restartRequired),
    launch: decodePatchLaunch(raw.launch),
    modules: mapArr(raw.modules, decodePatchModule),
    history: mapArr(raw.history, decodePatchRecord),
  };
}

export function decodeDiffSnapshotInfo(raw: unknown): BridgeDiffSnapshotInfo | null {
  if (!isObj(raw)) return null;

  return {
    snapshotId: str(raw.snapshotId),
    scopeId: num(raw.scopeId),
    entId: optStr(raw.entId),
    capturedUtc: str(raw.capturedUtc),
    entCount: num(raw.entCount),
  };
}

function decodeComponentDiff(raw: unknown): BridgeComponentDiff | null {
  if (!isObj(raw)) return null;

  return { name: str(raw.name), status: str(raw.status), before: optStr(raw.before), after: optStr(raw.after) };
}

function decodeEntDiff(raw: unknown): BridgeEntDiff | null {
  if (!isObj(raw)) return null;

  return {
    entId: str(raw.entId),
    label: optStr(raw.label),
    kind: optStr(raw.kind),
    status: str(raw.status),
    changes: mapArr(raw.changes, decodeComponentDiff),
  };
}

export function decodeDiffResult(raw: unknown): BridgeDiffResult | null {
  if (!isObj(raw)) return null;

  return {
    snapshotId: str(raw.snapshotId),
    scopeId: num(raw.scopeId),
    entId: optStr(raw.entId),
    capturedUtc: str(raw.capturedUtc),
    comparedUtc: str(raw.comparedUtc),
    addedEnts: num(raw.addedEnts),
    removedEnts: num(raw.removedEnts),
    changedEnts: num(raw.changedEnts),
    diffs: mapArr(raw.diffs, decodeEntDiff),
  };
}
