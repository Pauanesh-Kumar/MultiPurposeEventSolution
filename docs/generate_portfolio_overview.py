"""Render the combined Angular + .NET API portfolio PNG (requires Pillow)."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
FONTS = Path(r"C:\Windows\Fonts")

API = "https://github.com/Pauanesh-Kumar/MultiPurposeEventSolution"
UI = "https://github.com/Pauanesh-Kumar/Pauanesh-Kumar-MultiPurposeEvent-UI"
ARCH = API + "/blob/main/docs/architecture.md"
README_API = API + "#readme"
README_UI = UI + "#readme"


def f(size, bold=False):
	return ImageFont.truetype(str(FONTS / ("segoeuib.ttf" if bold else "segoeui.ttf")), size)


W, H = 1600, 1440
img = Image.new("RGB", (W, H), "#0b1120")
d = ImageDraw.Draw(img)

# Header
d.rectangle((0, 0, W, 8), fill="#61d7df")
d.text((80, 60), "FULL-STACK PORTFOLIO PROJECT", font=f(24, True), fill="#61d7df")
d.text((80, 100), "Multi-Purpose Event Solution", font=f(72, True), fill="#f4f7ff")
d.text((80, 195), "Angular 20 client + layered ASP.NET Core (.NET 10) Web API with JWT authentication and SQL Server",
	   font=f(28), fill="#b7c8e4")
d.text((80, 240), "Built by Pauanesh Kumar", font=f(24), fill="#9fb3d1")


def card(x, y, w, h, title, lines, accent="#79dbe5", size=24):
	d.rounded_rectangle((x, y, x + w, y + h), radius=24, fill="#16243d", outline="#34507a", width=2)
	d.text((x + 28, y + 24), title, font=f(30, True), fill=accent)
	for i, line in enumerate(lines):
		d.text((x + 28, y + 78 + i * 40), line, font=f(size), fill="#e6edf9")


# Overview
card(80, 300, 1440, 150, "Overview", [
	"Authors register, sign in and manage type-aware creative work (poetry, stories, songs, visual art, photography)",
	"with public / private / draft visibility and ownership enforced by the backend.",
], size=24)

# Two repo cards
card(80, 480, 700, 400, "Angular Frontend", [
	"Angular 20 + TypeScript, Bootstrap 5",
	"Standalone components, lazy-loaded routes",
	"Reactive forms, route guards, HTTP interceptors",
	"Public, User and Admin areas",
	"JWT handling (jwt-decode, js-cookie), RxJS",
	"Creativity create / list / edit / delete UI",
], accent="#ff8fa3")
card(820, 480, 700, 400, ".NET Backend API", [
	".NET 10, ASP.NET Core, Swagger / OpenAPI",
	"Clean layers: API, Application, Domain, Infrastructure",
	"EF Core + SQL Server, AutoMapper, Serilog",
	"JWT access + refresh tokens, BCrypt hashing",
	"xUnit, Moq, Bogus tests",
	"Docker, GitHub Actions, Bicep, Kubernetes (AKS)",
], accent="#79dbe5")

# Architecture strip
d.text((80, 915), "Architecture", font=f(30, True), fill="#79dbe5")
boxes = [("Angular UI", "#ff8fa3"), ("App.API", "#79dbe5"), ("App.Application", "#79dbe5"),
		 ("App.Domain", "#ffd479"), ("SQL Server", "#a6e3a1")]
bw, gap, y0 = 250, 47, 965
for i, (name, color) in enumerate(boxes):
	x = 80 + i * (bw + gap)
	d.rounded_rectangle((x, y0, x + bw, y0 + 80), radius=16, fill="#1a2b47", outline=color, width=3)
	tw = d.textlength(name, font=f(26, True))
	d.text((x + (bw - tw) / 2, y0 + 22), name, font=f(26, True), fill="#f4f7ff")
	if i < len(boxes) - 1:
		d.text((x + bw + 12, y0 + 18), "→", font=f(34, True), fill="#9fb3d1")
d.text((80, 1060), "Infrastructure implements Domain contracts (EF Core repositories, BCrypt, JWT) and is wired by the API composition root.",
	   font=f(22), fill="#9fb3d1")

# Links
d.rounded_rectangle((80, 1110, 1520, 1360), radius=24, fill="#111c32", outline="#34507a", width=2)
d.text((108, 1128), "Links", font=f(30, True), fill="#ffd479")
links = [
	("Backend API repo", API),
	("Angular UI repo", UI),
	("Architecture", ARCH),
	("README (API)", README_API),
	("README (UI)", README_UI),
]
for i, (label, url) in enumerate(links):
	y = 1170 + i * 34
	d.text((108, y), label, font=f(22, True), fill="#f4f7ff")
	d.text((420, y), url, font=f(20), fill="#7fb4ff")

d.text((80, 1385), "Status: auth and creativity CRUD implemented; commerce workflows and production Azure deployment are roadmap items.",
	   font=f(20), fill="#9fb3d1")

img.save(HERE / "portfolio-overview.png", optimize=True)
print("Created portfolio-overview.png")
