// Test only (reusable-workflows#327): a known-bad pattern the Semgrep job should flag. Do not merge.
export function runSnippet(code: string): unknown {
  return eval(code);
}
