namespace SmartSolutionsLab.Yumney.Shared.AI;

/// <summary>Prompt text shared by the LLM adapters.</summary>
public static class LlmPrompts
{
	/// <summary>Asks the model to answer again with valid JSON after a reply failed to parse.</summary>
	public const string JsonRepair = """
		Your previous response could not be parsed as JSON matching the required schema.
		Respond again with ONLY valid JSON matching the schema — no prose before or after,
		no markdown fences, no trailing commas.
		""";
}
