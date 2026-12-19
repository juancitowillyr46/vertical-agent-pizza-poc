namespace PizzaAgent.Api.Domain;

/// <summary>Expected business error. <c>Code</c> is part of the API contract.</summary>
public sealed record Error(string Code, string Title, string Detail, int Status);
