import { createReadStream, existsSync } from "node:fs";
import { createServer } from "node:http";
import { basename, join } from "node:path";

createServer((request, response) => {
  const file = join("e2e/fixtures/nusmods", basename(request.url ?? ""));
  if (!file.endsWith(".json") || !existsSync(file)) {
    response.writeHead(404).end();
    return;
  }
  response.writeHead(200, { "Content-Type": "application/json" });
  createReadStream(file).pipe(response);
}).listen(Number(process.argv[2]), "localhost");
