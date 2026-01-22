using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;

public class ApiConnection : MonoBehaviour
{
    [Serializable]
    public class CreateTaskResponseData
    {
        public string task_uuid;
    }

    [Serializable]
    public class CreateTaskResponse
    {
        public int code;
        public string msg;
        public CreateTaskResponseData data;
    }

    public async Task Main(string base64, string description, TextMeshProUGUI debug)
    {
        string API_KEY = "aea52926e9b15cab066c8d12ebe9df74";

        if (!base64.StartsWith("data:image"))
        {
            base64 = $"data:image/jpeg;base64,{base64}";
        }

        var body = new
        {
            model = "DINO-X-1.0",
            image = base64,
            prompt = new { type = "text", text = description },
            targets = new string[] { "bbox", "mask" },
            mask_format = "coco_rle",
            bbox_threshold = 0.25,
            iou_threshold = 0.8
        };

        string json = JsonConvert.SerializeObject(body);

        using var http = new HttpClient();

        // Passagem do token de autenticação
        http.DefaultRequestHeaders.Add("token", API_KEY);

        string createUrl = "https://api.deepdataspace.com/v2/task/dinox/detection";

        debug.text = "Enviando POST...";
        var response = await http.PostAsync(
            createUrl,
            new StringContent(json, Encoding.UTF8, "application/json")
        );

        string text = await response.Content.ReadAsStringAsync();

        var taskResp = JsonConvert.DeserializeObject<CreateTaskResponse>(text);

        if (taskResp.code != 0)
        {
            debug.text = "Erro ao criar tarefa!";
            return;
        }

        string taskUuid = taskResp.data.task_uuid;


        // ===============================
        //      POLLING DO RESULTADO
        // ===============================
        while (true)
        {
            string statusUrl = $"https://api.deepdataspace.com/v2/task_status/{taskUuid}";
            var statusResp = await http.GetAsync(statusUrl);
            string resultText = await statusResp.Content.ReadAsStringAsync();

            debug.text = resultText;
            
            try
            {
                var doc = JObject.Parse(resultText);
                var data = doc["data"];

                string status = data["status"]?.ToString();

                if (status == "success")
                {
                    var objects = data["result"]["objects"];

                    foreach (var obj in objects)
                    {
                        string category = obj["category"]?.ToString();
                        var bboxArr = obj["bbox"].Select(v => (double)v).ToArray();

                        //debug.text = $"Categoria: {category}";
                        debug.text = $"BBox: [{bboxArr[0]}, {bboxArr[1]}, {bboxArr[2]}, {bboxArr[3]}]";
                        FindFirstObjectByType<ARObjectTracker>().IntatiateCube((float)bboxArr[0], (float)bboxArr[1], (float)bboxArr[2], (float)bboxArr[3]);
                    }

                    break; // fim do polling
                }
            }
            catch
            {
                // Ignora erros de parsing enquanto ainda está rodando
            }

            await Task.Delay(2000);
        }
    }
}
