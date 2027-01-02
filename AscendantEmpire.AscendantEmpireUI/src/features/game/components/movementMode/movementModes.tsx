import type { ReactNode } from "react";
import { GiFlyingFlag, GiHoodedFigure, GiRun, GiWalkingBoot } from "react-icons/gi";
import type { MovementMode } from "@/types/map/MovementMode";

export interface MovementModePresentation {
  label: string;
  icon: ReactNode;
  stepCost: string;
  /** What the mode does to being seen. */
  beingSeen: string;
  /** What the mode does to spotting others. */
  spotting: string;
}

/** The order the picker lists the modes in. */
export const MOVEMENT_MODES: readonly MovementMode[] = ["Normal", "ForcedMarch", "Stealth", "Unafraid"];

/** The figures mirror MovementStepRules and SpottingRules on the server. */
export const MOVEMENT_MODE_PRESENTATION: Record<MovementMode, MovementModePresentation> = {
  Normal: { label: "Normal", icon: <GiWalkingBoot />, stepCost: "Normal step cost", beingSeen: "Normal to spot", spotting: "Spots others as normal" },
  ForcedMarch: { label: "Forced March", icon: <GiRun />, stepCost: "Half step cost", beingSeen: "Much easier to spot", spotting: "Worse at spotting others" },
  Stealth: { label: "Stealth", icon: <GiHoodedFigure />, stepCost: "+1 per step", beingSeen: "Much harder to spot", spotting: "Spots others as normal" },
  Unafraid: { label: "Unafraid", icon: <GiFlyingFlag />, stepCost: "Normal step cost", beingSeen: "Always spotted once in sight", spotting: "Spots others as normal" },
};
