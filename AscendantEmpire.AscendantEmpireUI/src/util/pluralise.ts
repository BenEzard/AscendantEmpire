/** The regular English plural of a name, going by its last word: "Company" → "Companies", "Spearman" → "Spearmen". One that reads as plural already, like "Corps" or "Guards", is left alone. */
export function pluralise(name: string): string {
  if (/[^aious]s$/i.test(name)) {
    return name;
  }

  if (/[^aeiou]y$/i.test(name)) {
    return `${name.slice(0, -1)}ies`;
  }

  if (/man$/.test(name)) {
    return `${name.slice(0, -2)}en`;
  }

  return /(s|x|z|ch|sh)$/i.test(name) ? `${name}es` : `${name}s`;
}
