(function () {
  "use strict";

  // 1. Mobile sidebar drawer
  const menuBtn = document.getElementById("menuToggle");
  const sidebar = document.getElementById("docsSidebar");
  const backdrop = document.getElementById("sidebarBackdrop");

  function setSidebarOpen(open) {
    if (!sidebar || !backdrop) return;
    sidebar.classList.toggle("open", open);
    backdrop.classList.toggle("open", open);
    if (menuBtn) menuBtn.setAttribute("aria-expanded", String(open));
  }

  if (menuBtn) {
    menuBtn.addEventListener("click", function () {
      setSidebarOpen(!sidebar.classList.contains("open"));
    });
  }
  if (backdrop) {
    backdrop.addEventListener("click", function () {
      setSidebarOpen(false);
    });
  }

  // 2. Copy-to-clipboard buttons on code blocks
  document.querySelectorAll(".copy-btn").forEach(function (btn) {
    btn.addEventListener("click", function () {
      const block = btn.closest(".code-block");
      const code = block ? block.querySelector("pre code") : null;
      if (!code) return;

      const text = code.textContent;
      if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(text).then(showCopied, fallbackCopy);
      } else {
        fallbackCopy();
      }

      function fallbackCopy() {
        const ta = document.createElement("textarea");
        ta.value = text;
        ta.style.position = "fixed";
        ta.style.opacity = "0";
        document.body.appendChild(ta);
        ta.select();
        try {
          document.execCommand("copy");
          showCopied();
        } finally {
          document.body.removeChild(ta);
        }
      }

      function showCopied() {
        const original = btn.textContent;
        btn.textContent = "COPIED";
        setTimeout(function () {
          btn.textContent = original;
        }, 1600);
      }
    });
  });

  // 3. Auto-build "On This Page" TOC + Scroll Spy
  const tocList = document.getElementById("tocList");
  const article = document.querySelector(".main-content");
  if (tocList && article) {
    const headings = Array.from(article.querySelectorAll("h2[id], h3[id]"));
    const tocLinks = [];

    headings.forEach(function (heading) {
      const li = document.createElement("li");
      const a = document.createElement("a");
      a.href = "#" + heading.id;
      a.textContent = heading.textContent.trim();
      if (heading.tagName === "H3") a.classList.add("toc-h3");
      li.appendChild(a);
      tocList.appendChild(li);
      tocLinks.push({ id: heading.id, link: a });
    });

    if (tocLinks.length > 0) {
      tocLinks[0].link.classList.add("active");

      const observer = new IntersectionObserver(
        function (entries) {
          entries.forEach(function (entry) {
            if (entry.isIntersecting) {
              tocLinks.forEach(function (item) {
                item.link.classList.toggle("active", item.id === entry.target.id);
              });
            }
          });
        },
        { rootMargin: "-84px 0px -70% 0px", threshold: 0 }
      );

      headings.forEach(function (h) {
        observer.observe(h);
      });
    }
  }

  // 4. Lightweight cross-page documentation search
  const searchInput = document.getElementById("docSearch");
  const searchResults = document.getElementById("searchResults");

  const searchIndex = [
    {
      title: "Introduction",
      page: "index.html",
      section: "Get Started",
      keywords: "overview streamtool streamer.bot free ko-fi credits nate1280 peterttx mixitup local bot"
    },
    {
      title: "Installation & Setup",
      page: "installation.html",
      section: "Get Started",
      keywords: "install dlls common references cphinline.cs streamtools.dll import actions .sb stream-tools-full.sb granular setup"
    },
    {
      title: "Importing Module Actions (.sb)",
      page: "installation.html#import-actions",
      section: "Installation",
      keywords: "import stream-tools-full.sb stream-tools.sb record-earning.sb raid-incoming_raid-ended.sb auto-shoutout.sb granular streamer.bot actions raid earnings triggers recordincomingraid recordoutgoingraid recordearning"
    },
    {
      title: "Included Modules Overview",
      page: "modules.html",
      section: "Modules",
      keywords: "action paywall auto shoutouts earnings tracker raid stats about tab data files json"
    },
    {
      title: "Action Paywall Module",
      page: "modules.html#action-paywall",
      section: "Modules",
      keywords: "action_paywall.json paywall soundboard tiers subscriber channel points refund checkpaywall bypass messages wired"
    },
    {
      title: "Auto Shoutouts Module",
      page: "modules.html#auto-shoutouts",
      section: "Modules",
      keywords: "auto_shoutout.json peterttx twitch username lookup regulars action"
    },
    {
      title: "Earnings Tracker Module",
      page: "modules.html#earnings-tracker",
      section: "Modules",
      keywords: "earnings_tracker.json record-earning.sb recordearning monthly subs resubs gifted bits kicks donations super chat sticker streamlabs streamelements ko-fi kofi patreon twitch kick youtube merge alias csv"
    },
    {
      title: "Earnings Tracker Action & Wiring",
      page: "installation.html#wiring-earnings-tracker",
      section: "Installation",
      keywords: "record-earning.sb stream-tools-full.sb recordearning triggers twitch kick youtube streamlabs streamelements ko-fi patreon earnings_tracker.json"
    },
    {
      title: "Raid Stats Module",
      page: "modules.html#raid-stats",
      section: "Modules",
      keywords: "raid_history.json incoming outgoing viewers sent received history"
    },
    {
      title: "Project Structure & Architecture",
      page: "architecture.html",
      section: "Architecture",
      keywords: "core streamtoolshost streamtoolswindow itoolmodule toolcontext tooluser toolaction modulemanifest cphinline warmup wpf theming"
    },
    {
      title: "Build & Release Pipeline",
      page: "architecture.html#build-pipeline",
      section: "Architecture",
      keywords: "build-release.ps1 github actions release.yml pr-check.yml dist modules.md"
    },
    {
      title: "Developer Guide & Contributing",
      page: "development.html",
      section: "Developer Guide",
      keywords: "contribute net481 c# 7.3 manifest.json itoolmodule pull request issue branch wpf sta usercontrol frameworkelement"
    },
    {
      title: "Theme Engine & Custom Themes",
      page: "development.html#theme-engine",
      section: "Developer Guide",
      keywords: "theme engine ithemeprovider customthemeprovider themepalette themekeys uifactory themedwindow themeddialogs numericstepper dark light auto fluent"
    },
    {
      title: "Creating manifest.json",
      page: "development.html#manifest-json",
      section: "Developer Guide",
      keywords: "manifest name version author collaborators description icon embedded resource"
    }
  ];

  if (searchInput && searchResults) {
    document.addEventListener("keydown", function (e) {
      if (e.key === "/" && document.activeElement !== searchInput &&
          !/INPUT|TEXTAREA/.test(document.activeElement.tagName)) {
        e.preventDefault();
        searchInput.focus();
      } else if (e.key === "Escape") {
        searchResults.classList.remove("open");
        searchInput.blur();
      }
    });

    searchInput.addEventListener("input", function () {
      const q = searchInput.value.trim().toLowerCase();
      if (!q) {
        searchResults.classList.remove("open");
        searchResults.innerHTML = "";
        return;
      }

      const matches = searchIndex.filter(function (item) {
        return (
          item.title.toLowerCase().includes(q) ||
          item.section.toLowerCase().includes(q) ||
          item.keywords.toLowerCase().includes(q)
        );
      });

      if (matches.length === 0) {
        searchResults.innerHTML =
          '<div class="search-result-item"><span class="search-result-title">No matching nodes</span><span class="search-result-meta">Try searching for "install", "manifest", "raid", or "shoutout"</span></div>';
      } else {
        searchResults.innerHTML = matches
          .map(function (m) {
            return (
              '<a class="search-result-item" href="' +
              m.page +
              '"><span class="search-result-title">' +
              m.title +
              '</span><span class="search-result-meta">' +
              m.section +
              " // " +
              m.page +
              "</span></a>"
            );
          })
          .join("");
      }
      searchResults.classList.add("open");
    });

    document.addEventListener("click", function (e) {
      if (!searchInput.contains(e.target) && !searchResults.contains(e.target)) {
        searchResults.classList.remove("open");
      }
    });
  }
})();
