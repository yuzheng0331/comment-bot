const http = require("http");
const fs = require("fs");
const OUT = "D:\\comment-bot\\out\\uia-report.json";
const HIST = "D:\\comment-bot\\out\\uia-report-history.log";
http.createServer((req, res) => {
  if (req.method === "POST" && req.url === "/report") {
    let body = "";
    req.on("data", c => (body += c));
    req.on("end", () => {
      try { fs.writeFileSync(OUT, body, "utf8"); fs.appendFileSync(HIST, body + "\n", "utf8"); } catch (_) {}
      res.writeHead(204, { "Access-Control-Allow-Origin": "*" }); res.end();
    });
    return;
  }
  res.writeHead(200); res.end("ok");
}).listen(8001, "0.0.0.0");