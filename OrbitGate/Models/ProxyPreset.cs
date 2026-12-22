namespace AntigravityGateway.Models
{
	public class ProxyPreset
	{
		public string Title { get; set; }

		public string Url { get; set; }

		public string Host { get; set; }

		public int Port { get; set; }

		public bool IsDirect { get; set; }

		public override string ToString()
		{
			return Title;
		}
	}
}
