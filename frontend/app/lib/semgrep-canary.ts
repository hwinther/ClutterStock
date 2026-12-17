// Test only (reusable-workflows#327): a known-bad pattern the Semgrep job should flag. Do not merge.
export function runSnippet(code: string): unknown {
  // eslint-disable-next-line no-eval
  return eval(code);
}
