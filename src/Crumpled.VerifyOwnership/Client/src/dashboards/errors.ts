interface ProblemDetailsLike {
  title?: unknown;
  detail?: unknown;
  errors?: unknown;
}

// A single validation-error entry might be a plain string (the classic ASP.NET Core
// ValidationProblemDetails shape, Record<string, string[]>) or an object with the message under some other
// property name - never assume, and never let an object reach the notification UI as-is (that's how you
// get a literal "[object Object]" rendered to the user).
function toMessageText(value: unknown): string | null {
  if (typeof value === "string" && value.length > 0) {
    return value;
  }
  if (value && typeof value === "object") {
    const obj = value as Record<string, unknown>;
    for (const key of ["errorMessage", "message", "detail", "title"]) {
      if (typeof obj[key] === "string" && obj[key]) {
        return obj[key] as string;
      }
    }
  }
  return null;
}

// ASP.NET Core's [ApiController] returns a validation-problem body on a 400 (e.g. a code that fails the id
// format regex) - the generated client types this as `unknown` since Swashbuckle doesn't declare a schema
// for it, so pull out the actual per-field validation messages when present rather than showing a generic
// "failed to save" with no explanation of why. Logged to the console too, so the raw shape is inspectable
// if this ever needs adjusting for a body shape not already handled here.
export function describeErrorForConsole(error: unknown): string {
  if (error instanceof Error) {
    return `${error.name}: ${error.message}`;
  }
  try {
    return JSON.stringify(error, null, 2) ?? String(error);
  } catch {
    return String(error);
  }
}

export function extractErrorMessage(error: unknown, fallback: string): string {
  console.error("Crumpled.VerifyOwnership: request failed ->", describeErrorForConsole(error));

  if (error && typeof error === "object") {
    const problem = error as ProblemDetailsLike;

    if (problem.errors && typeof problem.errors === "object") {
      const rawEntries = Array.isArray(problem.errors) ? problem.errors : Object.values(problem.errors);
      const messages = rawEntries.flat().map(toMessageText).filter((message): message is string => message !== null);
      if (messages.length > 0) {
        return messages.join(" ");
      }
    }

    const detailOrTitle = toMessageText(problem.detail) ?? toMessageText(problem.title);
    if (detailOrTitle) {
      return detailOrTitle;
    }
  }

  return fallback;
}
