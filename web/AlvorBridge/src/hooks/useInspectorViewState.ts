import { useCallback, useState } from "react";
import { shortGroup } from "../lib/format";
import type { BridgeEntDetail } from "../types/ents";

export interface InspectorViewState {
  readonly compFilter: string;
  readonly collapsedGroups: ReadonlySet<string>;
  readonly openTrees: ReadonlySet<string>;
  readonly setCompFilter: (value: string) => void;
  readonly toggleCompGroup: (groupName: string) => void;
  readonly setAllGroups: (collapse: boolean, detail: BridgeEntDetail | null) => void;
  readonly setTreeOpen: (key: string, open: boolean) => void;
  readonly resetOpenTrees: () => void;
}

export function useInspectorViewState(): InspectorViewState {
  const [compFilter, setCompFilter] = useState("");
  const [collapsedGroups, setCollapsedGroups] = useState<ReadonlySet<string>>(() => new Set());
  const [openTrees, setOpenTrees] = useState<ReadonlySet<string>>(() => new Set());

  const toggleCompGroup = useCallback((groupName: string) => {
    setCollapsedGroups((prev) => {
      const next = new Set(prev);
      if (next.has(groupName)) next.delete(groupName);
      else next.add(groupName);

      return next;
    });
  }, []);

  const setAllGroups = useCallback((collapse: boolean, detail: BridgeEntDetail | null) => {
    setCollapsedGroups(collapse && detail ? new Set(detail.components.map((c) => shortGroup(c.group))) : new Set());
  }, []);

  const setTreeOpen = useCallback((key: string, open: boolean) => {
    setOpenTrees((prev) => {
      if (open === prev.has(key)) return prev;

      const next = new Set(prev);
      if (open) next.add(key);
      else next.delete(key);

      return next;
    });
  }, []);

  const resetOpenTrees = useCallback(() => setOpenTrees(new Set()), []);

  return {
    compFilter,
    collapsedGroups,
    openTrees,
    setCompFilter,
    toggleCompGroup,
    setAllGroups,
    setTreeOpen,
    resetOpenTrees,
  };
}
