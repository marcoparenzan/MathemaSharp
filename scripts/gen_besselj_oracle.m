% Writes the BesselJ oracle for MathemaSharp.Core.Tests: run with octave-cli from any folder, then paste the lines of
% oracle.txt into the Points array of src/tests/MathemaSharp.Core.Tests/BesselJOracle.g.cs.
% Copyright (c) 2026 Marco Parenzan. MIT License.
nus = [0 1 2 3 5 10 20 0.5 1.5 2.7 -0.5 -1.3 -2 -3 7.25];
xs = [0 0.1 0.5 1 2 2.404825557695773 3 5 7.5 10 12 15 20 30 50 -1 -3.5];
fid = fopen('oracle.txt','w');
for nu = nus
  for x = xs
    if x < 0 && nu ~= round(nu), continue; end
    if x == 0 && nu < 0 && nu ~= round(nu), continue; end
    v = besselj(nu, x);
    fprintf(fid, '        (%.17g, %.17g, %.17g),\n', nu, x, real(v));
  end
end
fclose(fid);
