namespace AntigravityGateway.Models
{
	public class TestResult
	{
		public bool Success { get; set; }

		public string Ip { get; set; } = "—";


		public string CountryCode { get; set; } = "—";


		public string CountryName { get; set; } = "—";


		public string City { get; set; } = "";


		public string Region { get; set; } = "";


		public string Org { get; set; } = "";


		public string Flag { get; set; } = "\ud83c\udf0d";


		public string LocationDisplay { get; set; } = "—";


		public bool GoogleOk { get; set; }

		public bool IsRegionBlocked { get; set; }

		public bool IsSpamBlocked { get; set; }

		public string FailureReason { get; set; }

		public int EndpointsPassed { get; set; }

		public int EndpointsTotal { get; set; } = 4;


		public int LatencyMs { get; set; }

		public string ErrorMessage { get; set; }
	}
}
