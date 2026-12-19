export interface BridgePatchLaunchManifest {
  readonly schemaVersion: number;
  readonly projectPath: string;
  readonly assemblyPath: string;
  readonly pdbPath: string;
  readonly assemblySha256: string;
  readonly pdbSha256: string;
  readonly moduleMvid: string;
  readonly projectIdentityHash: string;
  readonly sdkVersion: string | null;
  readonly codeViewPath: string | null;
}

export interface BridgePatchModuleIdentity {
  readonly name: string;
  readonly moduleMvid: string;
  readonly assemblyPath: string;
  readonly assemblySha256: string;
  readonly pdbPath: string;
  readonly pdbSha256: string;
  readonly projectIdentityHash: string;
  readonly generation: number;
  readonly sourceHash: string | null;
  readonly restartRequired: boolean;
}

export interface BridgePatchRecord {
  readonly updateId: string;
  readonly generation: number;
  readonly moduleName: string;
  readonly sourceFile: string | null;
  readonly methodName: string | null;
  readonly status: string;
  readonly timestampUtc: string;
  readonly warnings: readonly string[];
  readonly error: string | null;
}

export interface BridgePatchCapabilities {
  readonly supported: boolean;
  readonly enabled: boolean;
  readonly disabledReason: string | null;
  readonly runtimeVersion: string;
  readonly processId: number;
  readonly maximumDeltaBytes: number;
  readonly restartRequired: boolean;
  readonly launch: BridgePatchLaunchManifest | null;
  readonly modules: readonly BridgePatchModuleIdentity[];
  readonly history: readonly BridgePatchRecord[];
}

export interface BridgeDiffSnapshotInfo {
  readonly snapshotId: string;
  readonly scopeId: number;
  readonly entId: string | null;
  readonly capturedUtc: string;
  readonly entCount: number;
}

export interface BridgeComponentDiff {
  readonly name: string;
  readonly status: string;
  readonly before: string | null;
  readonly after: string | null;
}

export interface BridgeEntDiff {
  readonly entId: string;
  readonly label: string | null;
  readonly kind: string | null;
  readonly status: string;
  readonly changes: readonly BridgeComponentDiff[];
}

export interface BridgeDiffResult {
  readonly snapshotId: string;
  readonly scopeId: number;
  readonly entId: string | null;
  readonly capturedUtc: string;
  readonly comparedUtc: string;
  readonly addedEnts: number;
  readonly removedEnts: number;
  readonly changedEnts: number;
  readonly diffs: readonly BridgeEntDiff[];
}
