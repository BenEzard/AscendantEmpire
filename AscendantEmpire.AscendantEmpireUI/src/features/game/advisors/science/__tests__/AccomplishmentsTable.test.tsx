import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import AccomplishmentsTable from "../AccomplishmentsTable";
import { discovered } from "./researchFixtures";

const TECHNOLOGIES = [discovered(1, "Language", 9), discovered(2, "hunting", 10), discovered(3, "Fire-Making", 9), discovered(4, "Tracking", 0)];

/** The rows top to bottom, each as its cells' text. */
function rows(): string[][] {
  return screen.getAllByTestId(/^accomplishment-\d+$/).map((row) => Array.from(row.querySelectorAll("td"), (cell) => cell.textContent ?? ""));
}

function names(): string[] {
  return rows().map(([name]) => name);
}

const clickHeader = (name: RegExp) => userEvent.click(screen.getByRole("button", { name }));

it("opens in name order, ignoring case, with the round beside each name", () => {
  render(<AccomplishmentsTable technologies={TECHNOLOGIES} />);

  expect(rows()).toEqual([
    ["Fire-Making", "9"],
    ["hunting", "10"],
    ["Language", "9"],
    ["Tracking", "0"],
  ]);
  expect(screen.getByRole("columnheader", { name: /Technology/ })).toHaveAttribute("aria-sort", "ascending");
  expect(screen.getByRole("columnheader", { name: /Round discovered/ })).not.toHaveAttribute("aria-sort");
});

it("reverses the names when the active header is clicked", async () => {
  render(<AccomplishmentsTable technologies={TECHNOLOGIES} />);

  await clickHeader(/Technology/);

  expect(names()).toEqual(["Tracking", "Language", "hunting", "Fire-Making"]);
});

it("sorts newest first by round, keeping one round's technologies in name order both ways", async () => {
  render(<AccomplishmentsTable technologies={TECHNOLOGIES} />);

  await clickHeader(/Round discovered/);
  expect(names()).toEqual(["hunting", "Fire-Making", "Language", "Tracking"]);
  expect(screen.getByRole("columnheader", { name: /Round discovered/ })).toHaveAttribute("aria-sort", "descending");

  await clickHeader(/Round discovered/);
  expect(names()).toEqual(["Tracking", "Fire-Making", "Language", "hunting"]);
});

it("returns to A to Z when the name header is clicked after sorting by round", async () => {
  render(<AccomplishmentsTable technologies={TECHNOLOGIES} />);

  await clickHeader(/Round discovered/);
  await clickHeader(/Technology/);

  expect(names()).toEqual(["Fire-Making", "hunting", "Language", "Tracking"]);
});

it("leaves the array it was given alone, since that array is the query cache's", async () => {
  const technologies = [...TECHNOLOGIES];
  render(<AccomplishmentsTable technologies={technologies} />);

  await clickHeader(/Round discovered/);

  expect(technologies).toEqual(TECHNOLOGIES);
});

it("says so when nothing has been discovered, rather than showing an empty table", () => {
  render(<AccomplishmentsTable technologies={[]} />);

  expect(screen.getByTestId("accomplishments-empty")).toHaveTextContent("You have not discovered any technologies yet.");
  expect(screen.queryByTestId("accomplishments-table")).not.toBeInTheDocument();
});
