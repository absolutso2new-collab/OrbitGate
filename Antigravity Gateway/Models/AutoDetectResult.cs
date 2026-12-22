namespace AntigravityGateway.Models
{
	public class AutoDetectResult
	{
		public bool Found { get; set; }

		public ProxyPreset Preset { get; set; }

		public TestResult Test { get; set; }

		public string Message { get; set; }

		public bool IsDirectWorking { get; set; }

		public bool IsLocalProxyWorking { get; set; }
	}
}
