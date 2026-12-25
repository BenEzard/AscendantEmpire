import { pluralise } from "../pluralise";

describe("pluralise", () => {
  it.each([
    ["Company", "Companies"],
    ["Platoon", "Platoons"],
    ["Convoy", "Convoys"],
    ["Torch", "Torches"],
    ["Spearman", "Spearmen"],
    ["Spearman Company", "Spearman Companies"],
    ["Class", "Classes"],
    ["Corps", "Corps"],
    ["Royal Guards", "Royal Guards"],
  ])("turns %s into %s", (name, plural) => {
    expect(pluralise(name)).toBe(plural);
  });
});
