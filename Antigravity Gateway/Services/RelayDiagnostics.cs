using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace AntigravityGateway.Services
{
	public static class RelayDiagnostics
	{
		private static Dictionary<string, object> Error(string json)
		{
			try
			{
				if (!(new JavaScriptSerializer
				{
					MaxJsonLength = 65536
				}.DeserializeObject(json) is Dictionary<string, object> dictionary))
				{
					return null;
				}
				if (dictionary.TryGetValue("error", out var value))
				{
					return (value as Dictionary<string, object>) ?? new Dictionary<string, object> { 
					{
						"message",
						value ?? ""
					} };
				}
				if (dictionary.TryGetValue("response", out var value2) && value2 is Dictionary<string, object> dictionary2 && dictionary2.TryGetValue("error", out value))
				{
					return value as Dictionary<string, object>;
				}
			}
			catch
			{
			}
			return null;
		}

		internal static bool HasError(string json)
		{
			return Error(json) != null;
		}

		public static RelayDiagnostic Analyze(string path, int code, string body)
		{
			string text = path.Split('?')[0];
			int num = text.LastIndexOf(':');
			text = ((num >= 0) ? text.Substring(num + 1) : text.Trim('/'));
			Dictionary<string, object> dictionary = Error(body ?? "");
			object value;
			string text2 = ((dictionary != null && dictionary.TryGetValue("status", out value)) ? Convert.ToString(value) : "");
			object value2;
			string text3 = ((dictionary != null && dictionary.TryGetValue("message", out value2)) ? Convert.ToString(value2) : "");
			object value3;
			int result;
			RelayDiagnostic relayDiagnostic = new RelayDiagnostic
			{
				Operation = text,
				IsGeneration = (text.IndexOf("GenerateContent", StringComparison.OrdinalIgnoreCase) >= 0),
				HttpCode = code,
				ApiCode = text2,
				ApiErrorNumber = ((dictionary != null && dictionary.TryGetValue("code", out value3) && int.TryParse(Convert.ToString(value3), out result)) ? result : 0),
				IsError = (code < 200 || code >= 300 || dictionary != null)
			};
			if (!relayDiagnostic.IsError)
			{
				relayDiagnostic.Explanation = (relayDiagnostic.IsGeneration ? "Ответ генерации получен; передача завершена." : "Служебный запрос выполнен. Доступность генерации этим не подтверждается.");
				return relayDiagnostic;
			}
			int num2 = ((relayDiagnostic.ApiErrorNumber > 0) ? relayDiagnostic.ApiErrorNumber : code);
			string text4 = text3.ToLowerInvariant();
			if (text4.Contains("location is not supported") || text4.Contains("unsupported location") || text4.Contains("not available in your country"))
			{
				relayDiagnostic.Explanation = "Google отклонил запрос из-за регионального ограничения.";
				relayDiagnostic.Advice = "Смените сервер в Happ или другом прокси-клиенте и повторите запрос.";
			}
			else if (num2 == 401 || text2 == "UNAUTHENTICATED")
			{
				relayDiagnostic.Explanation = "Google не принял авторизацию аккаунта.";
				relayDiagnostic.Advice = "Повторно войдите в аккаунт в Antigravity.";
			}
			else if (num2 == 429 || text2 == "RESOURCE_EXHAUSTED")
			{
				relayDiagnostic.Explanation = "Google ограничил запросы: квота модели, частота запросов или ограничения IP.";
				relayDiagnostic.Advice = "Проверьте лимиты модели. Подождите и повторите запрос; если лимиты свободны, проверьте другой сервер.";
			}
			else if (text4.Contains("image") && (text4.Contains("invalid") || text4.Contains("decode") || text4.Contains("corrupt")))
			{
				relayDiagnostic.Explanation = "Google не смог обработать изображение в запросе.";
				relayDiagnostic.Advice = "Замените вложение или откатите чат до сообщения с этой картинкой.";
			}
			else if (text2 == "INVALID_ARGUMENT" || num2 == 400)
			{
				relayDiagnostic.Explanation = "Google отклонил содержимое запроса. Конкретная причина не установлена.";
				relayDiagnostic.Advice = "Попробуйте ту же модель в новом чате. Если он работает, проверьте историю и вложения проблемного чата.";
				if (text2 == "FAILED_PRECONDITION")
				{
					relayDiagnostic.Explanation = "Не выполнено условие Google для этого запроса; региональный запрет не подтверждён.";
					relayDiagnostic.Advice = "Проверьте вход в аккаунт и доступность модели. Для точной причины нужны подробные логи.";
				}
			}
			else if (num2 == 403 || text2 == "PERMISSION_DENIED")
			{
				relayDiagnostic.Explanation = "Google отказал в доступе к этому действию или модели.";
				relayDiagnostic.Advice = "Проверьте аккаунт, тариф и доступ к выбранной модели.";
			}
			else if (num2 == 404 || text2 == "NOT_FOUND")
			{
				relayDiagnostic.Explanation = "Google не нашёл запрошенную модель или ресурс.";
				relayDiagnostic.Advice = "Обновите список моделей и выберите доступную модель.";
			}
			else if (num2 >= 500 || text2 == "INTERNAL" || text2 == "UNAVAILABLE")
			{
				relayDiagnostic.Explanation = "Google сообщил о сбое сервиса.";
				relayDiagnostic.Advice = "Повторите запрос позже. Если сбой сохраняется, проверьте другой сервер.";
			}
			else
			{
				relayDiagnostic.Explanation = "Запрос завершился ошибкой; причина по ответу не определена.";
				relayDiagnostic.Advice = "Включите подробные логи для диагностики.";
			}
			if (relayDiagnostic.ApiCode.Length > 80 || !Regex.IsMatch(relayDiagnostic.ApiCode, "^[A-Z0-9_]*$"))
			{
				relayDiagnostic.ApiCode = "";
			}
			return relayDiagnostic;
		}

		public static RelayDiagnostic TransportFailure(string path, bool timeout, bool interrupted)
		{
			RelayDiagnostic relayDiagnostic = Analyze(path, 502, "");
			relayDiagnostic.ApiCode = (interrupted ? "TRANSFER_INTERRUPTED" : (timeout ? "GATEWAY_TIMEOUT" : "CONNECTION_FAILED"));
			relayDiagnostic.HttpCode = (timeout ? 504 : 502);
			relayDiagnostic.Explanation = (interrupted ? "Передача ответа прервалась. Возможен обрыв связи или отмена запроса в Antigravity." : (timeout ? "Истекло время ожидания ответа Google." : "Релей не смог получить ответ Google: соединение, прокси или TLS."));
			relayDiagnostic.Advice = (interrupted ? "Если запрос не отменяли, повторите его и проверьте соединение." : "Проверьте Happ или свой прокси и повторите запрос.");
			return relayDiagnostic;
		}
	}
}
