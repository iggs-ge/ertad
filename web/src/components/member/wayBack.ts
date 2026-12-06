/** Where ?to= points, only if it is a page of this app. */
export function wayBack(params: URLSearchParams) {
  const to = params.get('to')
  return to && /^\/(?![/\\])/.test(to) ? to : null
}
