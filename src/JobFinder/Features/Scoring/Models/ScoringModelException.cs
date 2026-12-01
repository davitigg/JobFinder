namespace JobFinder.Features.Scoring.Models;

// The model could not be reached or refused service, whatever was asked; nothing is wrong with the jobs.
public sealed class ScoringModelException(string message, Exception? inner = null) : Exception(message, inner);

// The model or provider turned down this particular request: a refusal, a content filter, a request too
// large. Something in the jobs it carried caused it, so they are scored apart and the culprit is charged.
public sealed class ScoringRejectedException(string message, Exception? inner = null) : Exception(message, inner);
