/**
 * LeSoCo Apple-Style Scrollytelling Engine
 * Handles scroll-driven sticky transformations and intersection reveals.
 */

document.addEventListener('DOMContentLoaded', () => {
  // 1. Dynamic Year Update
  const yearEl = document.getElementById('year');
  if (yearEl) {
    yearEl.textContent = new Date().getFullYear();
  }

  // 2. Apple Scrollytelling Animation Engine
  const scrollyTrack = document.getElementById('scrollyTrack');
  const scrollyWatermark = document.getElementById('scrollyWatermark');
  const scrollyText = document.getElementById('scrollyText');
  const scrollyDevice = document.getElementById('scrollyDevice');
  const scrollyHint = document.getElementById('scrollyHint');
  const screenGlow = document.getElementById('screenGlow');

  function updateScrolly() {
    if (!scrollyTrack) return;
    const rect = scrollyTrack.getBoundingClientRect();
    const totalScroll = rect.height - window.innerHeight;
    if (totalScroll <= 0) return;

    const progress = Math.min(Math.max(-rect.top / totalScroll, 0), 1);

    // Phase 1 (0.0 -> 0.30): Text fades out & drifts upward; Watermark scales; Hint disappears
    if (scrollyText) {
      const textProgress = Math.min(progress / 0.30, 1);
      scrollyText.style.opacity = Math.max(1 - textProgress * 1.15, 0);
      scrollyText.style.transform = `translate(-50%, calc(-50% - ${textProgress * 70}px))`;
      scrollyText.style.pointerEvents = textProgress > 0.8 ? 'none' : 'auto';
    }

    if (scrollyWatermark) {
      const wmProgress = Math.min(progress / 0.40, 1);
      scrollyWatermark.style.opacity = Math.max(0.12 * (1 - wmProgress), 0);
      scrollyWatermark.style.transform = `translate(-50%, calc(-50% - ${wmProgress * 40}px)) scale(${1 + wmProgress * 0.1})`;
    }

    if (scrollyHint) {
      scrollyHint.style.opacity = Math.max(1 - (progress / 0.10), 0);
      scrollyHint.style.pointerEvents = progress > 0.08 ? 'none' : 'auto';
    }

    // Phase 2 & 3: Device rises from bottom, centers, then expands/scales up
    if (scrollyDevice) {
      // Rise to vertical center (42vh -> 0vh)
      const riseProgress = Math.min(progress / 0.40, 1);
      const yPos = 42 * (1 - riseProgress);

      // Scaling (0.75 -> 1.02 -> 1.15)
      let scale = 0.75 + (riseProgress * 0.27);
      if (progress > 0.40) {
        const zoomProgress = (progress - 0.40) / 0.60;
        scale = 1.02 + (zoomProgress * 0.13);
      }

      scrollyDevice.style.transform = `translate(-50%, calc(-50% + ${yPos}vh)) scale(${scale})`;
    }

    if (screenGlow) {
      const glowProgress = Math.min(Math.max((progress - 0.25) / 0.55, 0), 1);
      screenGlow.style.opacity = glowProgress * 0.7;
    }
  }

  if (scrollyTrack) {
    window.addEventListener('scroll', () => {
      requestAnimationFrame(updateScrolly);
    }, { passive: true });
    window.addEventListener('resize', updateScrolly);
    updateScrolly();
  }

  // 3. Apple Carousel Controls (if present)
  const track = document.getElementById('cardsTrack');
  const prevBtn = document.getElementById('prevBtn');
  const nextBtn = document.getElementById('nextBtn');

  if (track && prevBtn && nextBtn) {
    prevBtn.addEventListener('click', () => {
      const card = track.querySelector('.apple-card');
      const cardWidth = card ? card.offsetWidth + 24 : 400;
      track.scrollBy({ left: -cardWidth, behavior: 'smooth' });
    });

    nextBtn.addEventListener('click', () => {
      const card = track.querySelector('.apple-card');
      const cardWidth = card ? card.offsetWidth + 24 : 400;
      track.scrollBy({ left: cardWidth, behavior: 'smooth' });
    });
  }

  // 4. Reveal-on-Scroll IntersectionObserver
  const observer = new IntersectionObserver((entries) => {
    entries.forEach(entry => {
      if (entry.isIntersecting) {
        entry.target.classList.add('is-visible');
      }
    });
  }, { threshold: 0.12 });

  document.querySelectorAll('.reveal-on-scroll, .apple-content-row, .apple-specs-table').forEach(el => {
    el.classList.add('reveal-on-scroll');
    observer.observe(el);
  });
});
