/** The diorama stays opt-in while its native routes are being validated. */
export function hallDioramaEnabled(search = typeof window === 'undefined' ? '' : window.location.search) {
  return new URLSearchParams(search).get('hall') === 'diorama';
}
