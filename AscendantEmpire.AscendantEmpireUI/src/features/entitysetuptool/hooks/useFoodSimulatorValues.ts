import { useQuery } from "@tanstack/react-query";
import { getFoodSimulatorValues } from "../api/foodSimulatorApi";

/** Invalidate after a catalogue change made while the simulator is open, so it shows the figures the server now plays with. */
export const foodSimulatorValuesKey = ["food-simulator/values"] as const;

/** The figures the game plays with now, read afresh each time the simulator opens. */
export function useFoodSimulatorValues() {
  return useQuery({
    queryKey: foodSimulatorValuesKey,
    queryFn: ({ signal }) => getFoodSimulatorValues(signal),
    gcTime: 0,
    staleTime: Infinity,
  });
}
