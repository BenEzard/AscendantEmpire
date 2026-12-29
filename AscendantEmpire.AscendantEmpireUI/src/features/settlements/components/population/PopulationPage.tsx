import { useSettlementPopulationQuery } from "@/features/settlements/hooks/useSettlementPopulation";
import { formatNumberWithCommas } from "@/util/number";

export interface PopulationPageProps {
  gameId: number | undefined;
  playerId: number | undefined;
  settlementId: number | null;
}

/** The Settlement Manager's Population page: the people born in the settlement and those who joined it, round by round. */
export default function PopulationPage({ gameId, playerId, settlementId }: PopulationPageProps) {
  const enabled = gameId != null && playerId != null && settlementId != null;
  const { data, isError } = useSettlementPopulationQuery(gameId, playerId, settlementId, enabled);

  if (!enabled) {
    return <PageMessage>No settlement is selected.</PageMessage>;
  }

  if (isError) {
    return <PageMessage>The settlement's population could not be loaded.</PageMessage>;
  }

  if (data == null) {
    return <PageMessage>Loading population…</PageMessage>;
  }

  if (data.rounds.length === 0) {
    return <PageMessage>No births or arrivals have been recorded yet.</PageMessage>;
  }

  return (
    <div className="h-full overflow-auto">
      <table className="w-full max-w-md text-sm text-slate-700">
        <thead>
          <tr className="border-b border-slate-300 text-slate-500">
            <th scope="col" className="px-3 py-2 text-left font-semibold">
              Round
            </th>
            <th scope="col" className="px-3 py-2 text-right font-semibold">
              Births
            </th>
            <th scope="col" className="px-3 py-2 text-right font-semibold">
              Arrivals
            </th>
          </tr>
        </thead>
        <tbody>
          {data.rounds.map((round) => (
            <tr key={round.roundNumber} className="border-b border-slate-200">
              <td className="px-3 py-2 text-left">{round.roundNumber}</td>
              <td className="px-3 py-2 text-right tabular-nums">{formatNumberWithCommas(round.births)}</td>
              <td className="px-3 py-2 text-right tabular-nums">{formatNumberWithCommas(round.arrivals)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function PageMessage({ children }: { children: string }) {
  return <p className="p-4 text-center text-sm text-slate-500">{children}</p>;
}
