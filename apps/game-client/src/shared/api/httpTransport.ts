export class HttpError extends Error {
  public readonly status: number;
  public readonly body: unknown;

  public constructor(message: string, status: number, body: unknown) {
    super(message);
    this.name = 'HttpError';
    this.status = status;
    this.body = body;
  }
}

function getErrorMessage(body: unknown, fallback: string): string {
  if (
    typeof body === 'object' &&
    body !== null &&
    'message' in body &&
    typeof body.message === 'string'
  ) {
    return body.message;
  }

  if (
    typeof body === 'object' &&
    body !== null &&
    'errors' in body &&
    Array.isArray(body.errors) &&
    body.errors.length > 0 &&
    typeof body.errors[0] === 'string'
  ) {
    return body.errors.join(' ');
  }

  if (
    typeof body === 'object' &&
    body !== null &&
    'title' in body &&
    typeof body.title === 'string'
  ) {
    return body.title;
  }

  if (
    typeof body === 'object' &&
    body !== null &&
    'detail' in body &&
    typeof body.detail === 'string'
  ) {
    return body.detail;
  }

  if (typeof body === 'string' && body.trim().length > 0) {
    return body;
  }

  return fallback;
}

async function parseResponseBody(response: Response): Promise<unknown> {
  const mediaType = response.headers.get('content-type')?.split(';', 1)[0]?.trim().toLowerCase();

  if (response.status === 204) {
    return null;
  }

  if (mediaType === 'application/json' || mediaType?.endsWith('+json')) {
    return response.json();
  }

  return response.text();
}

export async function httpRequestTo<TResponse>(
  baseUrl: string,
  path: string,
  options: RequestInit = {},
  apiName = 'API',
): Promise<TResponse> {
  const headers = options.headers instanceof Headers || Array.isArray(options.headers)
    ? Object.fromEntries(new Headers(options.headers))
    : options.headers;
  const supplied = new Headers(headers);
  const response = await fetch(`${baseUrl}${path}`, {
    ...options,
    headers: {
      ...(!supplied.has('accept') ? { Accept: 'application/json' } : {}),
      ...(!supplied.has('content-type') ? { 'Content-Type': 'application/json' } : {}),
      ...headers,
    },
  });

  const body = await parseResponseBody(response);

  if (!response.ok) {
    throw new HttpError(
      getErrorMessage(
        body,
        `${apiName} request failed with status ${response.status}.`,
      ),
      response.status,
      body,
    );
  }

  return body as TResponse;
}
