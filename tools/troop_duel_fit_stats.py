"""The small-sample statistics of the duel fit (#1678): the Student t quantile, the chi-square survival function, the t
interval over pair estimates and the Cochran Q test with I squared. Pure standard library (the tools run without scipy);
each function is tested against literals of the published tables in tools/tests/test_troop_duel_fit.py."""
from __future__ import annotations

import math
import statistics


def _betacf(a: float, b: float, x: float) -> float:
    """Continued fraction of the regularized incomplete beta function (modified Lentz)."""
    tiny, qab, qap, qam = 1e-300, a + b, a + 1.0, a - 1.0
    c, d = 1.0, 1.0 - qab * x / qap
    d = 1.0 / (d if abs(d) > tiny else tiny)
    h = d
    for m in range(1, 400):
        m2 = 2 * m
        aa = m * (b - m) * x / ((qam + m2) * (a + m2))
        d = 1.0 + aa * d
        d = 1.0 / (d if abs(d) > tiny else tiny)
        c = 1.0 + aa / c
        c = c if abs(c) > tiny else tiny
        h *= d * c
        aa = -(a + m) * (qab + m) * x / ((a + m2) * (qap + m2))
        d = 1.0 + aa * d
        d = 1.0 / (d if abs(d) > tiny else tiny)
        c = 1.0 + aa / c
        c = c if abs(c) > tiny else tiny
        delta = d * c
        h *= delta
        if abs(delta - 1.0) < 1e-15:
            break
    return h


def betainc(a: float, b: float, x: float) -> float:
    """The regularized incomplete beta function I_x(a, b)."""
    if x <= 0.0:
        return 0.0
    if x >= 1.0:
        return 1.0
    front = math.exp(math.lgamma(a + b) - math.lgamma(a) - math.lgamma(b) + a * math.log(x) + b * math.log(1.0 - x))
    if x < (a + 1.0) / (a + b + 2.0):
        return front * _betacf(a, b, x) / a
    return 1.0 - front * _betacf(b, a, 1.0 - x) / b


def t_cdf(t: float, df: float) -> float:
    """P(T <= t) for a Student t with df degrees of freedom."""
    tail = 0.5 * betainc(df / 2.0, 0.5, df / (df + t * t))
    return 1.0 - tail if t > 0 else tail


def t_quantile(p: float, df: float) -> float:
    """The t with P(T <= t) = p, for 0.5 < p < 1, by bisection."""
    lo, hi = 0.0, 1.0
    while t_cdf(hi, df) < p:
        hi *= 2.0
    for _ in range(200):
        mid = (lo + hi) / 2.0
        lo, hi = (mid, hi) if t_cdf(mid, df) < p else (lo, mid)
    return (lo + hi) / 2.0


def chi2_sf(x: float, df: float) -> float:
    """P(chi-square with df degrees of freedom >= x): the regularized upper incomplete gamma function Q(df / 2, x / 2)."""
    if x <= 0.0:
        return 1.0
    a, y = df / 2.0, x / 2.0
    if y < a + 1.0:                       # series for P(a, y)
        term = total = 1.0 / a
        n = a
        for _ in range(2000):
            n += 1.0
            term *= y / n
            total += term
            if abs(term) < abs(total) * 1e-16:
                break
        return max(0.0, 1.0 - total * math.exp(-y + a * math.log(y) - math.lgamma(a)))
    tiny = 1e-300                         # continued fraction for Q(a, y)
    b = y + 1.0 - a
    c, d = 1.0 / tiny, 1.0 / b
    h = d
    for i in range(1, 2000):
        an = -i * (i - a)
        b += 2.0
        d = an * d + b
        d = 1.0 / (d if abs(d) > tiny else tiny)
        c = b + an / c
        c = c if abs(c) > tiny else tiny
        delta = d * c
        h *= delta
        if abs(delta - 1.0) < 1e-15:
            break
    return min(1.0, h * math.exp(-y + a * math.log(y) - math.lgamma(a)))


def t_interval(values, level: float = 0.90):
    """(mean, low, high, sd, df) of equal-weight values: mean +- t(0.95, n - 1) x sd / sqrt(n) for the two-sided 90 percent
    level. None under two values."""
    n = len(values)
    if n < 2:
        return None
    mean, sd = statistics.fmean(values), statistics.stdev(values)
    half = t_quantile(0.5 + level / 2.0, n - 1) * sd / math.sqrt(n)
    return mean, mean - half, mean + half, sd, n - 1


def cochran(estimates, variances) -> dict:
    """Cochran's Q of estimates with their own sampling variances (None or non-positive: the pair is left out), the p value of
    its chi-square test and I squared. Q, p and i2 are None when fewer than two pairs have a variance."""
    items = [(e, v) for e, v in zip(estimates, variances) if v is not None and v > 0.0]
    if len(items) < 2:
        return {"Q": None, "df": max(0, len(items) - 1), "p": None, "i2": None, "pairs": len(items)}
    weights = [1.0 / v for _, v in items]
    pooled = sum(w * e for w, (e, _) in zip(weights, items)) / sum(weights)
    q = sum(w * (e - pooled) ** 2 for w, (e, _) in zip(weights, items))
    df = len(items) - 1
    return {"Q": q, "df": df, "p": chi2_sf(q, df), "i2": max(0.0, (q - df) / q) if q > 0 else 0.0, "pairs": len(items)}
