"""Render portfolio graphics for the Angular + .NET + AI application (requires Pillow)."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
FONTS = Path(r"C:\Windows\Fonts")


def font(size, bold=False):
	return ImageFont.truetype(str(FONTS / ("segoeuib.ttf" if bold else "segoeui.ttf")), size)


def slide(title, subtitle, cards, footer):
	image = Image.new("RGB", (1600, 900), "#0b1120")
	draw = ImageDraw.Draw(image)
	draw.rectangle((0, 0, 1600, 8), fill="#61d7df")
	draw.text((80, 48), "FULL-STACK PORTFOLIO PROJECT", font=font(23, True), fill="#61d7df")
	draw.text((80, 95), title, font=font(56, True), fill="#f4f7ff")
	draw.text((80, 175), subtitle, font=font(26), fill="#b7c8e4")
	for i, (heading, lines, accent) in enumerate(cards):
		x = 80 + i * 490
		draw.rounded_rectangle((x, 270, x + 450, 700), radius=24, fill="#16243d", outline="#34507a", width=2)
		draw.text((x + 28, 298), heading, font=font(29, True), fill=accent)
		for n, line in enumerate(lines):
			draw.text((x + 28, 365 + n * 48), line, font=font(22), fill="#e6edf9")
	draw.text((80, 770), footer, font=font(21), fill="#9fb3d1")
	draw.text((80, 820), "Angular UI  ·  Main API  ·  Separate AI service", font=font(18, True), fill="#61d7df")
	return image


frames = [
	slide("Multi-Purpose Event Solution", "Angular 20 · ASP.NET Core / .NET 10 · SQL Server · server-side AI", [
		("ANGULAR UI", ["Creative-work workspace", "Public questions + sources", "Writing review + insights", "No AI keys in browser"], "#ff8fa3"),
		("MAIN API", ["Domain ports + DI wiring", "Infrastructure AI adapters", "EF Core + ML.NET trainer", "Public-poetry matches"], "#79dbe5"),
		("AI SERVICE", ["Public Q&A retrieval", "Optional writing review", "Hindi sentiment estimates", "Ollama or configured provider"], "#ffd479"),
	], "Implemented: creativity, media, feedback, AI assistance and public recommendations"),
	slide("Three services, clear boundaries", "The browser calls the main API; service credentials stay on the backend", [
		("BROWSER", ["Angular route and forms", "User-initiated AI review", "Displays answers and sources", "Treats labels as estimates"], "#ff8fa3"),
		("MAIN API", ["Application + Domain ports", "Infrastructure HTTP + EF", "Infrastructure ML.NET", "Validates source snapshots"], "#79dbe5"),
		("AI BACKEND", ["Separate application", "Temporary vector retrieval", "Configured model providers", "No guarantee of factuality"], "#ffd479"),
	], "Public source excerpts, requested drafts and comments may be sent to a configured provider"),
	slide("What is delivered and what remains", "A current portfolio view with implementation boundaries", [
		("DELIVERED", ["Type-aware creative work", "Media and public reactions", "Q&A, writing, sentiment", "Browser-seeded poetry matches"], "#79dbe5"),
		("VERIFICATION", ["Unit and contract tests", "Provider tests use fakes", "Live deployment needs checks", "SQL upgrades need validation"], "#ffd479"),
		("FOLLOW-UP", ["Commerce workflows absent", "Azure deployment not turnkey", "Provider consent and retention", "Production controls required"], "#ff8fa3"),
	], "See README and architecture docs for setup, security, privacy and deployment limitations"),
]

frames[0].save(HERE / "portfolio-overview.png", optimize=True)
frames[0].save(HERE / "freelancer-portfolio.png", optimize=True)
frames[0].save(HERE / "freelancer-portfolio.gif", save_all=True, append_images=frames[1:], duration=3800, loop=0, optimize=True)
print("Created portfolio-overview.png, freelancer-portfolio.png and freelancer-portfolio.gif")
